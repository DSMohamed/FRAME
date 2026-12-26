"""Run on an isolated test copy of FRAME under work/. Uses only the Python standard library."""
import base64, json, os, pathlib, subprocess as sp, sys, time, uuid, math
from array import array
ROOT = pathlib.Path(__file__).resolve().parents[1]
APP = (ROOT / "work" / (sys.argv[1] if len(sys.argv)>1 else "qa05")).resolve()
assert APP.parent == ROOT / "work"
ff = APP / "MediaTools" / "ffmpeg.exe"
probe = APP / "MediaTools" / "ffprobe.exe"
testname = "Test-" + uuid.uuid4().hex[:7]
out = ROOT / "work" / testname
out.mkdir()
print("Test path",out,flush=True)
flags = sp.CREATE_NO_WINDOW
def run(*args):
    return sp.check_output(list(map(str,args)),creationflags=flags)
def ffmpeg(*args):
    return run(ff,"-v","error","-nostdin",*args)
os.environ["DOTNET_ROOT"]=str(ROOT / "tools" / "dotnet")
p = sp.Popen([APP/"FRAME.exe","--mcp"],stdin=sp.PIPE,stdout=sp.PIPE,text=True,encoding="utf-8",creationflags=flags)
seq = 0
def rpc(method,params):
    global seq
    seq += 1
    p.stdin.write(json.dumps(dict(id=seq,jsonrpc="2.0",method=method,params=params))+"\n")
    p.stdin.flush()
    res=json.loads(p.stdout.readline())
    assert res["id"]==seq and "result" in res, res
    return res["result"]
def call(tool, fail=False, **kw):
    r=rpc("tools/call",dict(name="frame_"+tool,arguments=kw))
    if fail:
        assert r.get("isError"),r
        print("Expected rejection:",r["content"][0]["text"],flush=True)
        return
    assert not r.get("isError"),r
    if tool=="preview":return r["content"]
    return json.loads(r["content"][0]["text"])
def state():
    return call("status")
def render(name,encoder="cpu",height=720):
    started=time.monotonic()
    job=call("export",name=name,height=height,encoder=encoder)
    while job["state"]=="rendering":
        assert time.monotonic()-started<120,job
        time.sleep(.25)
        job=state()["export"]
    assert job["state"]=="complete",job
    print("Export",name,round(time.monotonic()-started,2),"seconds",flush=True)
    return pathlib.Path(job["path"])
def info(path):
    return json.loads(run(probe,"-v","error","-show_entries","stream=codec_name,width,height,nb_frames,duration,sample_rate","-of","json",path))["streams"]
def snaps(numbers,prefix="frame",**kw):
    for i in range(0,len(numbers),6):
        frames=numbers[i:i+6]
        content=call("preview",frames=frames,**kw)
        for n,r in zip(frames,content[1::2],strict=True):
            b=base64.b64decode(r["data"])
            assert b.startswith(b"\x89PNG")
            (out/f"{prefix}{n}.png").write_bytes(b)
def pixels(path,n=0):
    return ffmpeg("-ss",str(n/30),"-i",path,"-vf","scale=80:46","-frames:v","1","-pix_fmt","rgb24","-f","rawvideo","pipe:1")
def check_preview(file,numbers,prefix="frame",limit=8):
    errors={}
    for n in numbers:
        a=pixels(file,n)
        b=pixels(out/f"{prefix}{n}.png")
        assert a and len(a)==len(b)
        errors[n]=round(sum(abs(i-j) for i,j in zip(a,b))/len(a),2)
    print("8-bit mean absolute difference by frame",errors,flush=True)
    assert max(errors.values())<limit, errors
def audio_rms(file):
    raw=ffmpeg("-i",file,"-vn","-ac","1","-ar","8000","-f","s16le","pipe:1")
    ss=array("h",raw)
    return [round(math.sqrt(sum(x*x for x in ss[t:t+2000])/2000)) for t in range(0,len(ss)-1999,2000)]
try:
    init=rpc("initialize",dict(protocolVersion="2025-11-25",capabilities={},clientInfo=dict(name="FRAME test",version="1")))
    p.stdin.write('{"jsonrpc":"2.0","method":"notifications/initialized"}\n')
    tools=rpc("tools/list",{})["tools"]
    assert len(tools)>=10
    print("Connected",init["serverInfo"],len(tools),"tools",flush=True)
    print(call("launch"),flush=True)
    if state()["dirty"]:call("project",action="save",name=testname+"-recovered")

    assert init["serverInfo"]["version"]=="0.5.0"
    assert any(t["name"]=="frame_engine" for t in tools)
    call("project",action="showcase")
    def engine(action="status",**kw):return call("engine",action=action,**kw)
    def stats():return engine()["renderer"]
    def cache():return stats()["cache"]
    def wait():
        limit=time.monotonic()+30
        while time.monotonic()<limit:
            job=engine()["warm"]
            if job["state"]!="running":return job
            time.sleep(.05)
        raise AssertionError("Warm timeout")
    print("Initial engine",engine(),flush=True)
    rev=state()["revision"]
    engine("configure",mode="gpu",revision=rev-1,fail=True)
    engine("configure",cacheMB=1025,fail=True)
    engine("configure",readAhead=0,fail=True)
    engine("warm",startFrame=359,lengthFrames=2,fail=True)
    nums=[0,61,126,170,252,318]
    assert cache()["pressureClears"]>=0
    available=stats()["gpuAvailable"]
    engine("configure",mode="cpu",cacheMB=128,readAhead=6)
    assert stats()["route"]=="cpu" and state()["revision"]==rev
    snaps(nums,"cpu")
    assert stats()["cpuFrames"]>=len(nums)
    if available:
        engine("configure",mode="gpu")
        start=stats()["gpuFrames"]
        snaps(nums,"gpu")
        assert stats()["gpuFrames"]-start>=len(nums) and stats()["route"]=="d3d11"
        for n in nums:
            cpu,gpu=[pixels(out/f"{side}{n}.png") for side in ("cpu","gpu")]
            error=sum(abs(x-y) for x,y in zip(cpu,gpu))/len(cpu)
            print("CPU/GPU mean error",n,round(error,4),flush=True)
            assert len(cpu)==len(gpu)>0 and error<1.0
    else:
        engine("configure",mode="gpu",fail=True)
        assert stats()["error"]
    engine("clear")
    assert cache()["entries"]==0
    asset=state()["project"]["assets"][0]["id"]
    call("preview",frames=[15],assetId=asset)
    hits=cache()["hits"]
    call("preview",frames=[15],assetId=asset)
    assert cache()["hits"]>hits
    first=call("preview",frames=[127])
    hits=cache()["hits"]
    assert first==call("preview",frames=[127]) and cache()["hits"]>hits
    # Muting the only footage changes the requested frame. Undo recovers it.
    call("edit",operations=[dict(op="mute",track="V1",muted=True)])
    assert call("preview",frames=[127])[1]["data"]!=first[1]["data"]
    call("history",action="undo")
    assert first[1]["data"]==call("preview",frames=[127])[1]["data"]
    engine("configure",cacheMB=16)
    engine("warm",startFrame=0,lengthFrames=50,fail=True)
    for at in [5,30]:
        engine("warm",startFrame=at,lengthFrames=15)
        assert wait()["state"]=="complete"
    assert cache()["bytes"]<=16*1048576 and cache()["evictions"]>0
    engine("configure",cacheMB=0)
    call("preview",frames=[80])
    assert cache()["bytes"]==0
    engine("configure",cacheMB=256,readAhead=8)
    engine("warm",startFrame=0,lengthFrames=200)
    engine("cancel")
    assert wait()["state"]=="cancelled"
    engine("clear")
    time.sleep(.3)
    assert cache()["entries"]==0
    call("transport",action="play",startFrame=105)
    time.sleep(3)
    call("transport",action="pause")
    print("Cold playback",engine()["playback"],flush=True)
    assert engine()["playback"]["presented"]>40
    engine("clear")
    engine("warm",startFrame=105,lengthFrames=90)
    assert wait()["state"]=="complete"
    hits=cache()["rawHits"]
    call("transport",action="play",startFrame=105)
    time.sleep(2.4)
    pos=call("transport",action="pause")["playhead"]
    playback=engine()["playback"]
    print("Warm playback",pos,playback,flush=True)
    assert pos>146 and playback["presented"]>40 and cache()["rawHits"]-hits>40
    for f in [0,120,170,242]:
        call("transport",action="play",startFrame=f)
        time.sleep(.06)
        call("transport",action="pause")
    call("transport",action="seek",startFrame=65)
    time.sleep(.3)
    assert state()["playhead"]==65
    engine("configure",mode="auto")
    call("project",action="save",name=testname+"-check")
    call("project",action="showcase")
    print("Final engine",engine(),flush=True)
    print("ENGINE PASS")
finally:
    p.stdin.close()
    p.wait(timeout=10)
