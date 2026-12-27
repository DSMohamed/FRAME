# SPDX-License-Identifier: MPL-2.0
"""Isolate forced exits in a fresh executable copy. Never attach to a user's session."""
import array, json, os, pathlib, random, shutil, subprocess as sp, sys, tempfile, time, wave
from media_tools import ff

root=pathlib.Path(__file__).resolve().parents[1]
build=(root/"work"/(sys.argv[1] if len(sys.argv)>1 else "qa082")).resolve()
assert build.parent==root/"work"
os.environ["DOTNET_ROOT"]=str(root/"tools"/"dotnet")
out=pathlib.Path(tempfile.mkdtemp(dir=root/"work",prefix="stability-"))
# Copy the editor only. The desktop and pipe name are isolated by install directory.
for path in build.iterdir():
    if path.is_file() and path.suffix in (".exe",".dll",".json"):
        shutil.copy2(path,out)
exe=out/"FRAME.exe"
studio=out/"Studio"
rpc=sp.Popen([exe,"--mcp"],stdin=sp.PIPE,stdout=sp.PIPE,text=True,encoding="utf-8",creationflags=sp.CREATE_NO_WINDOW)
desktop=None

def call(tool,action=None,fail=False,**args):
    if action:args["action"]=action
    req=dict(jsonrpc="2.0",method="tools/call",id=1,params=dict(name="frame_"+tool,arguments=args))
    print(json.dumps(req),file=rpc.stdin,flush=True)
    result=json.loads(rpc.stdout.readline())["result"]
    msg=result["content"][0]["text"]
    if fail:
        assert result.get("isError"),msg[:160]
        return
    if result.get("isError"):raise RuntimeError(msg[:240])
    if tool=="preview":return result
    return json.loads(msg)

def start():
    global desktop
    assert desktop is None
    desktop=sp.Popen([exe],cwd=out)
    deadline=time.monotonic()+75
    while True:
        assert desktop.poll() is None,"Unexpected desktop exit"
        try:return call("status")
        except RuntimeError:
            if time.monotonic()>deadline:raise
            time.sleep(.15)

def interrupt():
    global desktop
    assert desktop.args==[exe] and desktop.poll() is None
    desktop.terminate()
    desktop.wait(timeout=10)
    desktop=None

def command(*args):
    return sp.check_output(list(map(str,args)),timeout=90,creationflags=sp.CREATE_NO_WINDOW)

def wait_proxy():
    deadline=time.monotonic()+60
    while time.monotonic()<deadline:
        job=call("proxy","status")["job"]
        if job["state"]!="running":return job
        time.sleep(.1)
    raise AssertionError(job)

def check_recovery():
    start()
    call("project","new",fps=25,shortEdge=720)
    ids=call("edit",operations=[dict(op="title",text="First",lengthFrames=80)])["clipIds"]
    child=call("nest","create",name="Chapter",clipIds=ids)
    call("nest","open",nestId=child["nestId"])
    before=call("status")["project"]
    call("edit",operations=[dict(op="title",text="Second",startFrame=80,lengthFrames=20)],fail=True)
    call("edit",operations=[dict(op="update",clipId=ids[0],text="Changed")])
    current=call("status")
    assert current["recovery"]["previous"] and current["project"]!=before
    interrupt()
    restored=start()
    assert restored["dirty"] and restored["project"]==current["project"]
    assert restored["recovery"]["source"]=="current"
    assert json.loads((studio/"Recovery.previous.frame").read_text(encoding="utf8"))==before
    call("edit",operations=[dict(op="update",clipId=ids[0],text="Final")])
    interrupt()
    (studio/"Recovery.frame").write_bytes(b"{broken")
    fallback=start()
    assert fallback["dirty"] and fallback["project"]==current["project"]
    assert fallback["recovery"]["source"]=="previous"
    assert any(p.read_bytes()==b"{broken" for p in (studio/"Projects").glob("Recovery-*.frame"))
    call("nest","close")
    call("project","save",name="Restored")
    assert not any(studio.glob("Recovery*.frame"))
    print("Forced desktop recovery, damaged primary and nested return path passed")

def fixtures():
    # First two angles have the same start. Add an 80 ms delay halfway through camera 2.
    rng=random.Random(42)
    pcm=array.array("h")
    for i in range(2600):
        peak=rng.randrange(200,22000)
        pcm.extend(rng.randint(-peak,peak) for j in range(80))
    for i in range(2):
        data=pcm if not i else pcm[:104000]+array.array("h",[0]*640)+pcm[104000:-640]
        with wave.open(str(out/f"a{i}.wav"),"wb") as w:
            w.setparams((1,2,8000,0,"NONE","NONE"))
            w.writeframes(data.tobytes())
    files=[]
    for i,rate in enumerate([24,25,30,48,50,60,"30000/1001","24000/1001"]):
        path=out/f"angle{i}.mp4"
        command(ff,"-v","error","-f","lavfi","-i",f"testsrc2=s=192x108:r={rate}:d=26","-i",out/f"a{int(i==1)}.wav",
                "-c:v","libx264","-threads","2","-preset","ultrafast","-c:a","aac","-ar","48000","-t","26",path)
        files.append(path)
    return files

def exercise():
    files=fixtures()
    call("project","new",fps=25,shortEdge=720)
    assets=call("import",paths=list(map(str,files)))["assets"]
    ids=[a["id"] for a in assets]
    assert len(ids)==8
    # Only damage the generated test copy and restore it before retrying.
    original=files[1].read_bytes()
    files[1].write_bytes(b"broken")
    call("proxy","generate",assetIds=ids[:2],maxEdge=640)
    failed=wait_proxy()
    assert failed["state"]=="error" and failed["canRetry"] and failed["prepared"]==1,failed
    assert not any(x["proxyPath"] for x in call("status")["project"]["assets"])
    files[1].write_bytes(original)
    call("proxy","retry",revision=-1,fail=True)
    call("proxy","retry",maxEdge=1280,fail=True)
    call("proxy","retry")
    done=wait_proxy()
    assert done["queue"]==ids[:2] and done["maxEdge"]==640 and done["state"]=="complete",done
    call("proxy","retry",fail=True)
    print("Two-item batch rolled back and retried at original size")
    angles=[dict(assetId=x) for x in ids]
    rev=call("status")["revision"]
    drift=call("multicam","drift",angles=angles[:3],revision=rev)
    shifts=[x["changeMs"] for x in drift["readings"]]
    assert abs(shifts[0]-80)<=10 and abs(shifts[1])<=10 and rev==call("status")["revision"],shifts
    print("Measured drift ms",shifts)
    multi=call("multicam","create",angles=angles,audioAngle=1,lengthFrames=600)
    call("multicam","live",clipId=multi["clipId"],startFrame=0)
    deadline=time.monotonic()+65
    frames=[]
    for angle in range(2,9):
        while time.monotonic()<deadline:
            state=call("multicam","liveStatus")
            assert state["state"] in ("starting","playing"),state
            if state["frame"]>=70*(angle-1):break
            time.sleep(.08)
        else:raise AssertionError(state)
        result=call("multicam","cut",angle=angle,revision=state["revision"])
        grid=result["grid"]
        assert grid["presented"]>=state["presented"] and grid["cuts"]==angle-1 and grid["angle"]==angle,grid
        assert grid["state"]=="playing" and call("status")["playing"]
        frames.append(grid["frame"])
    print("Eight angles, seven live cuts",frames,"presented",grid["presented"],"skipped",grid["skipped"])
    call("multicam","stop")
    clips=call("multicam","list")["clips"]
    assert [c["angle"] for c in clips]==list(range(1,9))
    assert [c["start"] for c in clips]==[0]+frames
    audio=[c for c in call("status")["project"]["clips"] if c["track"]=="A1"]
    assert len(audio)==1 and audio[0]["length"]==600
    call("history","undo")
    assert len(call("multicam","list")["clips"])==7
    call("history","redo")
    saved=call("project","save",name="Cuts")["fileName"]
    # Mount nothing. Point one generated source at an unused local drive letter.
    import ctypes
    drives=ctypes.windll.kernel32.GetLogicalDrives()
    letter=next(chr(65+i) for i in reversed(range(3,26)) if not drives&(1<<i))
    sparse=json.loads(pathlib.Path(saved).read_text(encoding="utf8"))
    for clip in sparse["clips"]:clip["start"]+=180000
    sparse["assets"][0]["path"]=letter+":/missing/angle0.mp4"
    path=out/"long.frame"
    path.write_text(json.dumps(sparse),encoding="utf8")
    call("project","open",path=str(path))
    assert call("status")["library"]["offline"]==ids[:1]
    assert call("status")["durationFrames"]==180600
    assert call("preview",frames=[180010])["content"][1]["mimeType"]=="image/png"
    call("relink","folder",path=str(out))
    assert not call("status")["library"]["offline"]
    assert call("status")["project"]["assets"][0]["proxyPath"] is None
    assert call("preview",frames=[180010])["content"][1]["mimeType"]=="image/png"
    print("Missing drive, offline proxy and two-hour seek passed")
    call("project","save",name="Reconnected")
    call("project","new")
    assert call("proxy","status")["job"]["queue"]==[]
    call("proxy","retry",fail=True)

try:
    check_recovery()
    exercise()
    print("STABILITY PASS")
finally:
    rpc.stdin.close()
    rpc.wait(timeout=12)
    if desktop is not None and desktop.poll() is None:interrupt()
