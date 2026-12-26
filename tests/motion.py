"""Run on an isolated test copy of FRAME under work/. Uses only the Python standard library."""
import base64, json, os, pathlib, subprocess as sp, sys, time, uuid, math
from array import array
ROOT = pathlib.Path(__file__).resolve().parents[1]
APP = (ROOT / "work" / (sys.argv[1] if len(sys.argv)>1 else "debug03")).resolve()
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
    assert init["serverInfo"]["version"]=="0.3.0"
    assert {"frame_motion","frame_motion_info","frame_track"}.issubset({t["name"] for t in tools})
    call("project",action="showcase")
    assert state()["project"]["name"]=="Adrift"
    snaps([1,129,180,240,300],"adrift")
    def motion(*ops,fail=False):
        return call("motion",operations=ops,revision=state()["revision"],fail=fail)
    def key(cid,prop,f,v,ease="linear",**kw):
        return dict(op="key",clipId=cid,property=prop,frame=f,value=v,ease=ease,**kw)
    def value(cid,prop,f):
        return call("motion_info",clipId=cid,frame=f)["sample"]["values"][prop]
    call("project",action="new")
    moving=out/"target.mp4"
    ffmpeg("-f","lavfi","-i","color=c=0x142033:s=640x360:d=2:r=30",
           "-f","lavfi","-i","color=c=0xff6e48:s=64x48:r=30:d=2,drawbox=x=6:y=6:w=28:h=18:c=white:t=fill,drawbox=x=38:y=26:w=16:h=18:c=black:t=fill",
           "-f","lavfi","-i","sine=frequency=440:duration=2",
           "-filter_complex","[0:v][1:v]overlay=x=60+6*n:y=112+2*n[v]","-map","[v]","-map","2:a","-c:v","libx264","-crf","12","-c:a","aac",moving)
    call("import",paths=[str(moving)],append=True)
    cid=state()["project"]["clips"][0]["id"]
    def tracked(mode,**params):
        job=call("track",action="start",clipId=cid,box=dict(left=58/640,top=106/360,width=80/640,height=64/360),
                 mode=mode,revision=state()["revision"],**params)
        start=time.monotonic()
        while job["state"]=="running":
            time.sleep(.2); job=call("track",action="status",includePoints=True)
            assert time.monotonic()-start<60
        print(mode,job["state"],job["message"],flush=True)
        assert job["state"]=="complete",job
        errors=[max(abs(pt["x"]*640-(98+6*i)),abs(pt["y"]*360-(138+2*i))) for i,pt in enumerate(job["points"])]
        assert max(errors)<4,max(errors)
        print("Max track error",max(errors),"pixels",flush=True)
        return job
    ref=rpc("tools/call",{"name":"frame_track","arguments":dict(action="reference",clipId=cid)})
    assert ref.get("content",[{}])[-1].get("type")=="image",ref
    tracked("analyze")
    job=call("track",action="apply",mode="label",text="TRACKED")
    label=job["appliedClipId"]
    assert abs(value(label,"x",20)-((98+120)/320-1))<.01
    snaps([0,25,59],"label")
    call("history",action="undo")
    assert len(state()["project"]["clips"])==1
    tracked("blur")
    snaps([0,25,59],"blur")
    assert value(cid,"maskBlur",20)==32
    call("history",action="undo")
    overlay=call("edit",operations=[dict(op="title",text="FOLLOW",lengthFrames=60)])["clipIds"][0]
    tracked("follow",targetClipId=overlay)
    assert abs(value(overlay,"y",45)-((138+90)/180-1))<.01
    call("history",action="undo")
    call("history",action="undo")
    rev=state()["revision"]
    motion(key(cid,"zoom",0,1),key(cid,"zoom",61,1.5),fail=True)
    assert state()["revision"]==rev
    motion(key(cid,"x",0,-.5,"hold"),key(cid,"x",25,.5),dict(op="moveKey",clipId=cid,property="x",frame=25,toFrame=35))
    assert value(cid,"x",34)==-.5 and value(cid,"x",35)==.5
    motion(dict(op="removeKey",clipId=cid,property="x",frame=35))
    assert value(cid,"x",35)==-.5
    motion(dict(op="clearKeys",clipId=cid,property="x"))
    assert value(cid,"x",35)==0
    catalog=call("motion_info")
    assert len(catalog["parameters"])==26
    for curve in catalog["easings"]:
        motion(key(cid,"opacity",0,0,curve),key(cid,"opacity",50,1))
        print("Easing",curve,value(cid,"opacity",25))
        assert 0<=value(cid,"opacity",25)<=1
    motion(dict(op="clearEffect",clipId=cid,property="opacity"))
    assert value(cid,"opacity",25)==1
    motion(*[key(cid,"gain",i,.7+.25*math.sin(i*.6),"bezier") for i in range(40)])
    volumeMovie=render(testname+"-volume")
    assert int(info(volumeMovie)[0]["nb_frames"])==60
    motion(dict(op="clearKeys",clipId=cid))
    motion(key(cid,"x",0,-.3),key(cid,"x",50,.3),key(cid,"rotation",0,0,"bezier",x1=.2,x2=.7,y1=0,y2=1),key(cid,"rotation",59,66),
           key(cid,"gain",0,0),key(cid,"gain",55,1),key(cid,"zoom",0,1),key(cid,"zoom",59,1.5),key(cid,"brightness",0,0),key(cid,"brightness",59,.2))
    assert abs(value(cid,"x",25))<1e-6
    before=value(cid,"rotation",44)
    right=call("edit",operations=[dict(op="split",clipId=cid,startFrame=30)])["clipIds"][0]
    assert abs(value(right,"rotation",14)-before)<1e-5
    call("history",action="undo")
    motion(dict(op="effect",clipId=cid,property="vignette",value=.35))
    saved=call("project",action="save",name=testname+"-animated")["fileName"]
    call("project",action="open",path=saved)
    assert abs(value(cid,"rotation",44)-before)<1e-5
    nums=[0,12,25,40,58]
    snaps(nums,"motion")
    mp=render(testname+"-motion")
    print("Keyframed volume",audio_rms(mp),flush=True)
    assert audio_rms(mp)[0]<audio_rms(mp)[-1]*.35
    assert int(info(mp)[0]["nb_frames"])==60
    check_preview(mp,nums,"motion",limit=6)
    call("project",action="example")
    clips=state()["project"]["clips"]
    first,second,third=[c["id"] for c in clips if c["track"]=="V1"]
    catalog=call("motion_info")
    for preset in catalog["presets"]:
        motion(dict(op="preset",clipId=first,preset=preset))
        snaps([110],preset)
    motion(dict(op="resetEffects",clipId=first))
    for prop,val in dict(blur=3.0,pixelate=8,shake=.6,flipX=1,flipY=1,grain=.2,warmth=.25).items():
        motion(dict(op="effect",clipId=first,property=prop,value=val))
        snaps([110],prop)
    motion(dict(op="resetEffects",clipId=first))
    for style in catalog["transitions"]:
        motion(dict(op="transition",clipId=second,style=style,lengthFrames=21))
        snaps([130],style)
    print("Transition and effect previews",catalog["transitions"],flush=True)
    motion(dict(op="transition",clipId=second,style="iris",lengthFrames=21),
           dict(op="transition",clipId=third,style="slideLeft",lengthFrames=25),
           key(first,"zoom",0,1,"smooth"),key(first,"zoom",119,1.16),dict(op="preset",clipId=first,preset="sunset"))
    call("transport",action="play",startFrame=105)
    time.sleep(2.5)
    pos=call("transport",action="pause")["playhead"]
    print("Playback through transition",pos,flush=True)
    assert pos>140
    nums=[0,58,119,120,130,140,240,252,280,358]
    snaps(nums,"reel")
    movie=render(testname+"-reel","nvidia",1080)
    assert int(info(movie)[0]["nb_frames"])==360
    check_preview(movie,nums,"reel",limit=7)
    call("project",action="save",name=testname+"-reel")
    call("project",action="new")
    call("project",action="showcase")
    print("MOTION TESTS PASSED",flush=True)
finally:
    try:
        if state()["dirty"]:call("project",action="save",name=testname+"-diagnostic")
    finally:
        p.stdin.close()
        p.wait(timeout=10)

