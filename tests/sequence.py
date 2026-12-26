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
    call("project",action="example")
    assert init['serverInfo']['version']=='0.5.0'
    call('project',action='new')

    assert {"frame_source","frame_tracks","frame_link"} <= {t["name"] for t in tools}
    def rows(action,**kw):return call("tracks",action=action,**kw)
    def src(action,**kw):return call("source",action=action,**kw)
    def edit(op,**kw):return call("edit",operations=[dict(op=op,**kw)])
    def doc():return state()["project"]
    def row(t):return sorted([c for c in doc()["clips"] if c["track"]==t],key=lambda c:c["start"])
    def times(t):return [(c["start"],c["length"]) for c in row(t)]
    def undo():call("history",action="undo")
    v=out/"test.mp4"
    ffmpeg("-f","lavfi","-i","color=c=red:s=320x180:r=30:d=2","-f","lavfi","-i","sine=frequency=550:duration=2","-c:v","libx264","-c:a","aac",v)
    b=out/"blue.mp4"
    ffmpeg("-f","lavfi","-i","color=c=blue:s=320x180:r=30:d=2","-c:v","libx264",b)
    a,blue=[x["id"] for x in call("import",paths=[str(v),str(b)])["assets"]]
    stale=state()["revision"]
    assert rows("add",kind="video",name="Overlay")["track"]=="V3"
    rows("add",kind="audio",revision=stale,fail=True)
    assert rows("add",kind="audio")["track"]=="A3"
    rows("rename",track="A3",name="Voice")
    rows("down",track="V3")
    assert rows("list")["tracks"]==["T","V2","V3","V1","A1","A2","A3"]
    rows("up",track="V3")
    rows("up",track="V3",fail=True)
    rows("remove",track="A2")
    src("open",assetId=a)
    src("seek",frame=15)
    src("markIn")
    assert src("markOut",frame=44)["source"]["lengthFrames"]==30
    src("markOut",frame=13,fail=True)
    src("play")
    time.sleep(.5)
    assert not src("pause")["source"]["playing"]
    src("patch",videoTrack="V3",audioTrack="A3",mode="both")
    src("insert",assetId=blue,fail=True)
    vid,aud=src("insert")["clipIds"]
    assert state()["playhead"]==30 and row("V3")[0]["in"]==.5
    assert row("A3")[0]["link"]==row("V3")[0]["link"] and row("V3")[0]["videoOnly"]
    rows("remove",track="V3",fail=True)
    edit("update",clipId=aud,startFrame=5,lengthFrames=25,sourceSeconds=.6)
    assert times("V3")==[(5,25)] and abs(row("V3")[0]["in"]-.6)<.00001
    undo()
    edit("split",clipId=vid,startFrame=10)
    assert times("V3")==times("A3")==[(0,10),(10,20)]
    assert len(set(c["link"] for c in row("A3")))==2
    call("precision",action="roll",clipId=vid,frames=3)
    assert times("A3")==times("V3")==[(0,13),(13,17)]
    undo()
    edit("delete",clipId=aud,ripple=True)
    assert times("V3")==times("A3")==[(0,20)]
    undo();undo()
    call("link",action="unlink",clipId=aud)
    edit("update",clipId=vid,startFrame=2)
    assert times("A3")==[(0,30)]
    call("link",action="link",clipId=vid,otherClipId=aud,fail=True)
    undo()
    call("link",action="link",clipId=vid,otherClipId=aud)
    edit("duplicate",clipId=aud)
    assert times("A3")==times("V3")==[(0,30),(30,30)]
    undo()
    edit("add",assetId=blue,track="V1",lengthFrames=30)
    edit("title",text="Sync",startFrame=8,lengthFrames=10)
    rows("sync",track="T",enabled=True)
    src("insert",startFrame=10,inFrame=0,outFrame=4)
    assert times("T")==[(8,2),(15,8)] and times("V1")==[(0,30)]
    assert times("A3")==times("V3")==[(0,10),(10,5),(15,20)]
    undo()
    src("overwrite",startFrame=10,inFrame=0,outFrame=4,mode="video")
    assert times("T")==[(8,10)] and times("A3")==[(0,10),(15,15)]
    undo()
    call("precision",action="ripple",clipId=vid,frames=-5)
    assert times("A3")==times("V3")==[(0,25)]
    undo()
    call("precision",action="extract",track="V3",startFrame=10,frames=5)
    assert times("V3")==times("A3")==[(0,10),(10,15)] and times("T")==[(8,2),(10,3)]
    undo()
    call("precision",action="slip",clipId=aud,frames=3)
    assert row("A3")[0]["in"]==row("V3")[0]["in"]==.6
    undo()
    src("overwrite",mode="audio",audioTrack="A1",startFrame=0,inFrame=12,outFrame=12)
    assert times("A1")==[(0,1)] and times("V3")==[(0,30)]
    undo()
    assert src("clear")["source"]["lengthFrames"]==60
    src("open",assetId=blue)
    src("patch",mode="both",fail=True)
    src("close")
    assert state()["source"] is None
    rows("mute",track="T",enabled=True)
    saved=call("project",action="save",name=testname)["fileName"]
    before=doc()
    call("project",action="open",path=saved)
    assert doc()==before and doc()["version"]==4 and doc()["syncLocks"]==["T"] and doc()["trackNames"]["A3"]=="Voice"
    snaps([0,20])
    movie=render(testname)
    check_preview(movie,[0,20])
    levels=audio_rms(movie)
    print("Linked RMS",levels)
    assert 1200<levels[1]<2600 and pixels(movie)[0]>200
    rows("mute",track="A3",enabled=True)
    rows("down",track="V3");rows("down",track="V3")
    call("motion",operations=[dict(op="effect",clipId=vid,property="warmth",value=.1)])
    snaps([0],"lower")
    assert pixels(out/"lower0.png")[2]>200
    silent=render(testname+"-muted")
    assert max(audio_rms(silent))<10 and pixels(silent)[2]>200
    call("project",action="save",name=testname+"-mute")
    call("project",action="new")
    c=edit("add",assetId=call("import",paths=[str(v)])["assets"][0]["id"])["clipIds"][0]
    call("link",action="separate",clipId=c,audioTrack="A2")
    assert times("A2")==times("V1")==[(0,60)]
    edit("delete",clipId=c)
    assert not doc()["clips"]
    call("project",action="save",name=testname+"-end")
    rows("remove",track="V1")
    rows("remove",track="V2",fail=True)
    rows("remove",track="A1")
    edit("add",assetId=doc()["assets"][0]["id"])
    assert times("V2")==[(0,60)]
    call("project",action="save",name=testname+"-fallback")
    call("project",action="new")
    a=call("import",paths=[str(v)])["assets"][0]["id"]
    for i in range(9):rows("add",kind="audio")
    call("edit",operations=[dict(op="add",assetId=a,track="A"+str(i),lengthFrames=15,gain=.08) for i in range(1,12)])
    dense=render(testname+"-layers")
    assert min(audio_rms(dense))>500
    call("project",action="save",name=testname+"-layers")
    print("SEQUENCE PASS")
finally:
    p.stdin.close()
    p.wait(timeout=10)
