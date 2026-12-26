"""Run on an isolated test copy of FRAME under work/. Uses only the Python standard library."""
import base64, json, os, pathlib, subprocess as sp, sys, time, uuid, math
from array import array
ROOT = pathlib.Path(__file__).resolve().parents[1]
APP = (ROOT / "work" / (sys.argv[1] if len(sys.argv)>1 else "debug")).resolve()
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
    call("project",action="example")
    sample=state()
    assert sample["durationFrames"]==360
    demo=render(testname+"-demo","nvidia",1080)
    print("Demo",info(demo),audio_rms(demo)[:5],flush=True)
    assert int(info(demo)[0]["nb_frames"])==360
    numbers=[0,91,100,119,120,239,240,263,280,338,350,359]
    snaps(numbers)
    check_preview(demo,numbers,limit=5)
    call("project",action="new",name="QA",ratio="9:16")
    v=out/"test video's [take 1].mp4"
    img=out/"logo.png"
    ffmpeg("-f","lavfi","-i","color=c=0xFF2010:s=640x360:r=30:d=1","-f","lavfi","-i","color=c=0x10FF20:s=640x360:r=30:d=1","-f","lavfi","-i","sine=frequency=512:duration=2","-filter_complex","[0:v][1:v]concat=n=2:v=1:a=0[v]","-map","[v]","-map","2:a","-c:v","libx264","-c:a","aac",v)
    ffmpeg("-f","lavfi","-i","color=c=blue:s=144x144","-frames:v","1",img)
    assets=call("import",paths=[str(v),str(img),sample["project"]["assets"][3]["path"]])["assets"]
    print("Imported",[(a["kind"],a["duration"],a["audio"]) for a in assets],flush=True)
    assert assets[0]["audio"] and assets[1]["kind"]=="image" and assets[2]["kind"]=="audio"
    s=state()
    call("edit",revision=s["revision"]-1,operations=[dict(op="format",ratio="1:1")],fail=True)
    added=call("edit",revision=s["revision"],operations=[
        dict(op="add",assetId=assets[0]["id"],lengthFrames=60,track="V1"),
        dict(op="add",assetId=assets[1]["id"],lengthFrames=20,startFrame=10,track="V2",zoom=.3,x=.4,y=-.4,opacity=.8),
        dict(op="add",assetId=assets[2]["id"],lengthFrames=45,startFrame=15,track="A2",gain=.5),
        dict(op="title",text="FRAME #1 · 50%: it's working!",startFrame=5,lengthFrames=46,backdrop=True,y=.55,fadeIn=6,fadeOut=6),
    ])["clipIds"]
    call("edit",operations=[dict(op="update",clipId=added[0],gain=.1),dict(op="add",assetId=assets[0]["id"],track="V1",startFrame=1)],fail=True)
    assert state()["project"]["clips"][0]["gain"]==1
    call("project",action="new",fail=True)
    right=call("edit",operations=[dict(op="split",clipId=added[0],startFrame=30)])["clipIds"][0]
    call("edit",operations=[dict(op="update",clipId=right,gain=0),dict(op="mute",track="A2",muted=True)])
    call("history",action="undo")
    assert state()["project"]["muted"]==[]
    call("history",action="redo")
    assert state()["project"]["muted"]==["A2"]
    path=call("project",action="save",name=testname)["fileName"]
    call("project",action="save",name=testname,fail=True)
    call("project",action="open",path=path)
    assert state()["project"]["clips"][-1]["in"]==1
    call("transport",action="seek",startFrame=12)
    call("transport",action="play")
    time.sleep(1.1)
    pos=call("transport",action="pause")["playhead"]
    print("Playback reached",pos,flush=True)
    assert pos>12
    snaps([0,30],"source",assetId=assets[0]["id"])
    nums=[0,8,10,12,29,30,45,49,52,59]
    snaps(nums,"mix")
    result=render(testname)
    streams=info(result)
    print("Final",streams,flush=True)
    assert streams[0]["height"]==1280 and streams[0]["width"]==720 and int(streams[0]["nb_frames"])==60
    assert streams[1]["codec_name"]=="aac" and abs(float(streams[1]["duration"])-2)<.04
    levels=audio_rms(result)
    print("Quarter second RMS",levels,flush=True)
    assert min(levels[:3])>500 and max(levels[-3:])<10
    check_preview(result,nums,"mix")
    for frame,channel in [(29,0),(30,1),(59,1)]:
        center=pixels(result,frame)[(80*23+40)*3:][:3]
        assert center[channel]>200,(frame,tuple(center))
    call("export",name=testname,fail=True)
    call("project",action="example")
    call("export",name=testname+"-cancel",height=2160,encoder="cpu")
    call("cancel_export")
    time.sleep(.8)
    job=state()["export"]
    assert job["state"]=="cancelled" and not pathlib.Path(job["path"]).exists(),job
    call("project",action="new")
    call("import",paths=[str(v)],append=True)
    first=state()["project"]["clips"][0]["id"]
    edits=[dict(op="split",clipId=first,startFrame=f) for f in range(58,0,-2)]
    call("edit",operations=edits)
    assert len(state()["project"]["clips"])==30
    montage=render(testname+"-montage","nvidia")
    print("Montage",info(montage),audio_rms(montage),flush=True)
    assert int(info(montage)[0]["nb_frames"])==60 and min(audio_rms(montage))>500
    call("transport",action="play",startFrame=0)
    time.sleep(3.5)
    pos=call("transport",action="pause")["playhead"]
    print("Montage playback reached",pos,flush=True)
    assert pos>=59
    call("project",action="save",name=testname+"-montage")
    call("project",action="new",ratio="1:1")
    media=call("import",paths=[str(v)])["assets"][0]
    call("edit",operations=[
        dict(op="add",assetId=media["id"],lengthFrames=30,speed=2,startFrame=0,fadeIn=5,fadeOut=5),
        dict(op="add",assetId=media["id"],lengthFrames=60,speed=.5,startFrame=36,sourceSeconds=1,zoom=1.5),
    ])
    test_frames=[0,6,14,15,27,30,35,36,65,95]
    snaps(test_frames,"speed")
    speed=render(testname+"-speed")
    assert int(info(speed)[0]["nb_frames"])==96
    check_preview(speed,test_frames,"speed",limit=6)
    call("project",action="save",name=testname+"-speed")
    if (ROOT/"work"/"voice.wav").exists():
        call("project",action="new")
        call("import",paths=[str(ROOT/"work"/"voice.wav")],append=True)
        before=state()
        audio=before["project"]["clips"][0]["id"]
        def speech(action):
            job=call("speech",action=action,clipId=audio,language="en")
            begin=time.monotonic()
            while job["state"]=="running":
                assert time.monotonic()-begin<120
                time.sleep(.3)
                job=call("speech",action="status")
            print("Speech",action,job,flush=True)
            assert job["state"]=="complete"
            return job["segments"]
        assert len(speech("trim"))>=2
        assert state()["durationFrames"]<before["durationFrames"]-30
        call("history",action="undo")
        assert "video" in " ".join(x["text"] for x in speech("captions")).lower()
        assert any(c["track"]=="T" for c in state()["project"]["clips"])
        snaps([40],"subtitle")
        call("project",action="save",name=testname+"-speech")
    call("project",action="new")
    call("project",action="example")
    print("INTEGRATION PASSED",flush=True)
finally:
    p.stdin.close()
    p.wait(timeout=10)
