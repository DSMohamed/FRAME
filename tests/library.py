# SPDX-License-Identifier: MPL-2.0
"""MCP integration checks for the media library, nests, proxy routing and camera cuts."""
import base64, json, os, pathlib, subprocess as sp, sys, time, uuid
from media_tools import ff, probe

root = pathlib.Path(__file__).resolve().parents[1]
app = (root/"work"/(sys.argv[1] if len(sys.argv)>1 else "qa082")).resolve()
assert app.parent == root/"work"
os.environ["DOTNET_ROOT"]=str(root/"tools"/"dotnet")
name="Media-"+uuid.uuid4().hex[:8]
out=root/"work"/name
out.mkdir()
def run(*args):
    return sp.check_output(list(map(str,args)),creationflags=sp.CREATE_NO_WINDOW,timeout=60)
def fixture(path,color,width=1280):
    run(ff,"-v","error","-f","lavfi","-i",f"color=c={color}:s={width}x{width*9//16}:r=25:d=2",
        "-f","lavfi","-i","sine=frequency=660:duration=2","-c:v","libx264","-preset","ultrafast","-c:a","aac",path)
red,blue=out/"red.mp4",out/"blue.mp4"
fixture(red,"red")
fixture(blue,"blue",640)
p=sp.Popen([app/"FRAME.exe","--mcp"],stdin=sp.PIPE,stdout=sp.PIPE,text=True,encoding="utf-8",creationflags=sp.CREATE_NO_WINDOW)
def call(tool,action=None,fail=False,**kw):
    if action:kw["action"]=action
    request=dict(jsonrpc="2.0",method="tools/call",id=1,params=dict(name="frame_"+tool,arguments=kw))
    print(json.dumps(request),file=p.stdin,flush=True)
    result=json.loads(p.stdout.readline())["result"]
    if fail:
        assert result.get("isError"),result
        print("Expected rejection",result["content"][0]["text"][:125])
        return
    assert not result.get("isError"),result["content"][0]["text"][:300]
    if tool=="preview" or action in ("preview","liveFrame"):return result["content"]
    return json.loads(result["content"][0]["text"])
def status():return call("status")
def doc():return status()["project"]
def png(n,**args):
    path=out/(uuid.uuid4().hex+".png")
    path.write_bytes(base64.b64decode(call("preview",frames=[n],**args)[1]["data"]))
    return path
def rgb(path,n=0):
    return tuple(run(ff,"-v","error","-ss",str(n/25),"-i",path,"-frames:v","1","-vf","scale=4:4","-pix_fmt","rgb24","-f","rawvideo","pipe:1")[:3])
def export(suffix):
    job=call("export",name=name+suffix,encoder="cpu")
    deadline=time.monotonic()+90
    while job["state"]=="rendering":
        assert time.monotonic()<deadline
        time.sleep(.2)
        job=status()["export"]
    assert job["state"]=="complete",job
    return job["path"]
def save(suffix):return call("project","save",name=name+suffix)["fileName"]
try:
    call("launch")
    if status()["dirty"]:save("-recovered")
    call("project","new",fps=25,shortEdge=720)
    b=call("bins","create",name="Cameras")["binId"]
    call("bins","select",binId=b)
    a,z=[x["id"] for x in call("import",paths=[str(red),str(blue)])["assets"]]
    assert all(x["binId"]==b for x in doc()["assets"])
    call("bins","rename",binId=b,name="Shoot")
    call("bins","create",name="SHOOT",fail=True)
    sub=call("bins","create",name="Day",parentId=b)["binId"]
    alternate=call("bins","create",name="Day")["binId"]
    call("bins","reparent",binId=b,parentId=sub,fail=True)
    call("bins","reparent",binId=sub,fail=True)
    call("bins","move",assetIds=[z],binId=sub)
    assert set(call("bins","list")["report"]["visible"])=={a,z}
    call("bins","reparent",binId=sub,parentId=alternate)
    assert call("bins","list")["report"]["visible"]==[a]
    call("bins","delete",binId=alternate)
    assert next(x for x in doc()["bins"] if x["id"]==sub)["parentId"] is None
    call("bins","move",assetIds=[z])
    assert call("bins","list")["report"]["visible"]==[a]
    call("bins","delete",binId=b)
    assert len(doc()["assets"])==2
    call("history","undo")
    assert call("bins","select",search="BLUE")["report"]["visible"]==[z]
    call("bins","select")
    call("proxy","generate",assetId=a,maxEdge=640)
    call("proxy","cancel")
    deadline=time.monotonic()+40
    while call("proxy","status")["job"]["state"]=="running":
        assert time.monotonic()<deadline
        time.sleep(.1)
    # A very fast encode may already have completed by the time cancel is read.
    assert call("proxy","status")["job"]["state"] in ("cancelled","complete")
    call("proxy","generate",assetIds=[a,a],fail=True)
    call("proxy","generate",assetIds=[a,z],maxEdge=640)
    call("bins","move",assetIds=[z],binId=b)
    deadline=time.monotonic()+60
    while True:
        job=call("proxy","status")["job"]
        if job["state"]!="running":break
        assert time.monotonic()<deadline
        time.sleep(.15)
    assert job["state"]=="complete",job
    assert job["prepared"]==2 and job["queue"]==[a,z]
    assert all(x["proxyPath"] and x["binId"]==b for x in doc()["assets"])
    call("history","undo")
    assert all(x["proxyPath"] is None for x in doc()["assets"])
    call("history","redo")
    call("proxy","detach",assetId=z)
    proxy=pathlib.Path(doc()["assets"][0]["proxyPath"])
    assert int(run(probe,"-v","error","-select_streams","v","-show_entries","stream=width","-of","csv=p=0",proxy))==640
    call("proxy","detach",assetId=a)
    assert proxy.is_file()
    # Deliberately use a different picture to prove preview and master routing.
    call("proxy","attach",assetId=a,path=str(blue))
    assert rgb(png(0,assetId=a))[2]>200
    angles=[dict(assetId=a),dict(assetId=z,offsetFrames=5)]
    call("multicam","create",angles=angles,lengthFrames=47,fail=True)
    first=call("multicam","create",angles=angles,audioAngle=1,lengthFrames=40)["clipId"]
    assert rgb(png(3))[2]>200
    assert rgb(export("-original"))[0]>200
    call("proxy","enable",enabled=False)
    assert rgb(png(3))[0]>200
    assert len(call("multicam","preview",clipId=first,startFrame=10))==4
    second=call("multicam","cut",angle=2,clipId=first,startFrame=15)["clipId"]
    assert abs(next(c["in"] for c in doc()["clips"] if c["id"]==second)-.8)<1e-6
    assert rgb(png(14))[0]>200 and rgb(png(15))[2]>200
    call("multicam","switch",clipId=second,angle=1)
    assert rgb(png(25))[0]>200
    call("history","undo")
    call("multicam","flatten",clipId=first)
    assert len(call("multicam","list")["clips"])==1
    call("history","undo")
    assert len([c for c in doc()["clips"] if c["track"]=="A1"])==1
    print("Proxy and camera routing passed")
    call("edit",operations=[dict(op="title",text="Live",startFrame=0,lengthFrames=10)])
    ids=[c["id"] for c in doc()["clips"]]
    nest=call("nest","create",clipIds=ids,name="Interview")
    key=nest["nestId"]
    call("nest","place",nestId=key,startFrame=20,fail=True)
    call("nest","place",nestId=key,startFrame=40)
    assert status()["durationFrames"]==80 and rgb(png(62))[2]>200
    call("nest","open",nestId=key)
    assert len(doc()["clips"])==4
    call("sequence","set",fps=50)
    changed=doc()
    assert changed["nests"][0]["length"]==80 and changed["parent"][1]["start"]==80
    assert next(c for c in changed["clips"] if c["id"]==second)["angles"][1]["offsetFrames"]==10
    call("history","undo")
    inner=call("nest","create",clipIds=ids,name="Recursive")["nestId"]
    call("nest","open",nestId=inner)
    rev=status()["revision"]
    call("nest","open",nestId=key,fail=True)
    call("nest","place",nestId=key,track="V2",startFrame=0,fail=True)
    assert status()["revision"]==rev
    deep=save("-deep")
    call("project","open",path=deep)
    assert doc()["version"]==7
    assert doc()["nestPath"]==[key] and doc()["editingNest"]==inner
    assert call("nest","close")["editingNest"]==key
    innerclip=doc()["clips"][0]["id"]
    call("nest","close")
    assert rgb(png(62))[2]>200 and rgb(export("-deep-export"),62)[2]>200
    call("nest","open",nestId=key)
    call("nest","unpack",clipId=innerclip)
    call("nest","remove",nestId=inner)
    second=next(c["id"] for c in doc()["clips"] if c["angles"] and c["start"]==15)
    call("multicam","switch",clipId=second,angle=1)
    saved=save("-inside")
    legacy=json.loads(pathlib.Path(saved).read_text(encoding="utf-8-sig"))
    legacy["version"]=6
    legacy.pop("nestPath")
    for item in legacy["bins"]:item.pop("parentId",None)
    migrated=out/"v6.frame"
    migrated.write_text(json.dumps(legacy),encoding="utf-8")
    call("project","open",path=str(migrated))
    assert doc()["version"]==7 and doc()["editingNest"]==key and doc()["fps"]==25
    call("nest","close")
    assert all(rgb(png(n))[0]>200 for n in (22,62))
    call("nest","open",nestId=key)
    call("multicam","switch",clipId=second,angle=2)
    call("motion",operations=[dict(op="key",clipId=second,property="zoom",frame=0,value=1.02)])
    call("nest","close")
    movie=export("-nested")
    assert rgb(movie,12)[0]>200 and rgb(movie,18)[2]>200 and rgb(movie,63)[2]>200
    assert max(run(ff,"-v","error","-i",movie,"-vn","-ac","1","-f","u8","pipe:1"))>130
    call("edit",operations=[dict(op="split",clipId=nest["clipId"],startFrame=20)])
    assert rgb(png(24))[2]>200
    call("history","undo")
    call("nest","unpack",clipId=nest["clipId"])
    assert len(doc()["clips"])==5
    call("history","undo")
    call("nest","remove",nestId=key,fail=True)
    call("nest","rename",nestId=key,name="Interview final")
    call("nest","resize",nestId=key,lengthFrames=20,fail=True)
    call("nest","resize",nestId=key,lengthFrames=50)
    meta=call("nest","list")["nests"][0]
    assert meta["lengthFrames"]==50 and meta["name"]=="Interview final"
    call("edit",operations=[dict(op="delete",clipId=i) for i in meta["instances"]])
    assert not call("nest","remove",nestId=key)["nests"]
    call("history","undo")
    call("history","undo")
    call("edit",operations=[dict(op="remove_asset",assetId=z)],fail=True)
    call("proxy","enable",enabled=True)
    saved=save("-offline")
    moved=out/"moved"
    moved.mkdir()
    red.rename(moved/red.name)
    call("project","open",path=saved)
    assert status()["library"]["offline"]==[a] and rgb(png(12))[2]>200
    call("export",name=name+"-blocked",fail=True)
    call("proxy","enable",enabled=False)
    assert max(rgb(png(12)))<10
    short=out/"short.mp4"
    run(ff,"-v","error","-i",blue,"-t","0.2","-c:v","libx264","-c:a","aac",short)
    rev=status()["revision"]
    call("relink","replace",assetId=a,path=str(short),fail=True)
    assert status()["revision"]==rev
    call("relink","folder",path=str(moved),revision=-1,fail=True)
    import shutil
    other=out/"other"
    other.mkdir()
    shutil.copy(moved/red.name,other/red.name)
    call("relink","folder",path=str(out),recursive=True,fail=True)
    (other/red.name).rename(other/"alternate.mp4")
    call("relink","folder",path=str(out),recursive=True)
    assert status()["library"]["offline"]==[] and rgb(png(12))[0]>200
    assert doc()["assets"][0]["proxyPath"] is None
    call("relink","replace",assetId=a,path=str(blue))
    assert rgb(png(12))[2]>200
    call("history","undo")
    assert rgb(png(12))[0]>200
    save("-restored")
    call("project","showcase")
    call("project","new",fps=25)
    import random, wave, array
    rng=random.Random(17)
    samples=array.array("h")
    for i in range(600):
        amp=rng.randrange(300,18000)
        samples.extend(rng.randint(-amp,amp) for j in range(80))
    with wave.open(str(out/"sync.wav"),"wb") as w:
        w.setparams((1,2,8000,0,"NONE","NONE"))
        w.writeframes(samples.tobytes())
    paths=[]
    for i,delay in enumerate([400,0,160]):
        path=out/f"cam{i}.mp4"
        run(ff,"-v","error","-f","lavfi","-i","testsrc2=s=320x180:r=25:d=6","-i",out/"sync.wav",
            "-af",f"adelay={delay},aresample=48000","-t","6","-c:v","libx264","-preset","ultrafast","-c:a","aac",path)
        paths.append(str(path))
    cams=call("import",paths=paths+[str(moved/red.name),str(blue)])["assets"]
    angles=[dict(assetId=x["id"]) for x in cams]
    call("multicam","sync",angles=angles[3:],fail=True)
    sync=call("multicam","sync",angles=angles[:3])
    print("Audio correlation",sync["scores"])
    assert [x["offsetFrames"] for x in sync["angles"]]==[10,0,4],sync
    live=call("multicam","create",angles=sync["angles"],audioAngle=2)
    def frames():
        deadline=time.monotonic()+20
        while time.monotonic()<deadline:
            g=call("multicam","liveStatus")
            assert g["state"] in ("starting","playing"),g
            if g["presented"]>=3:return g
            time.sleep(.06)
        raise AssertionError(g)
    call("multicam","live",clipId=live["clipId"],startFrame=5)
    g=frames()
    assert g["frame"]>5 and status()["playing"]
    image=call("multicam","liveFrame")
    assert image[1]["mimeType"]=="image/png" and len(image[1]["data"])>4096
    import struct
    assert struct.unpack(">II",base64.b64decode(image[1]["data"])[16:24])==(720,136)
    cut=call("multicam","cut",angle=2,revision=g["revision"])
    assert frames()["clipId"]==cut["clipId"]
    assert call("multicam","stop")["state"]=="closed"
    assert not status()["playing"]
    assert [x["angle"] for x in call("multicam","list")["clips"]]==[1,2]
    save("-live")
    # Exercise the published limits with short local media, including both grid rows.
    call("project","new",fps=25)
    parent=None
    for depth in range(16):
        parent=call("bins","create",name="Scene",parentId=parent)["binId"]
    call("bins","create",name="Too deep",parentId=parent,fail=True)
    for i in range(3,8):
        path=out/f"cam{i}.mp4"
        shutil.copy(paths[i%3],path)
        paths.append(str(path))
    eight=[dict(assetId=x["id"]) for x in call("import",paths=paths)["assets"]]
    multi=call("multicam","create",angles=eight)
    call("multicam","live",clipId=multi["clipId"],startFrame=0)
    frames()
    tiled=call("multicam","liveFrame")
    assert struct.unpack(">II",base64.b64decode(tiled[1]["data"])[16:24])==(960,272)
    call("multicam","stop")
    call("multicam","switch",clipId=multi["clipId"],angle=8)
    placement=multi["clipId"]
    chain=[]
    for depth in range(8):
        placed=call("nest","create",name=f"Scene {depth}",clipIds=[placement])
        placement=placed["clipId"]
        chain.append(placed["nestId"])
    call("nest","create",name="Too deep",clipIds=[placement],fail=True)
    expected=call("preview",frames=[8])[1]["data"]
    for key in reversed(chain):call("nest","open",nestId=key)
    assert doc()["nestPath"]==chain[:0:-1] and doc()["editingNest"]==chain[0]
    assert call("preview",frames=[8])[1]["data"]==expected
    for key in chain:
        assert doc()["editingNest"]==key
        call("nest","close")
    assert doc()["editingNest"] is None
    save("-limits")
    print("Camera, bin and nesting limits passed")
    call("project","showcase")
    print("LIBRARY PASS")
finally:
    if status()["dirty"]:save("-diagnostic")
    p.stdin.close()
    p.wait(timeout=12)
