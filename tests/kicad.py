"""Run only on the hosted KiCad job. Never load an incoming board in pcbnew."""
import json
import re
from pathlib import Path
import subprocess
import pcbnew as pcb

out=Path("artifacts/boards").resolve()
out.mkdir(parents=True,exist_ok=True)
cli=["dotnet","src/Cli/bin/Debug/net10.0/Cli.dll"]
project=out/"trial.mrlab"

def query(tool,**request):
    value=subprocess.run([*cli,tool,project],input=json.dumps(request),text=True,capture_output=True,timeout=20)
    reply=json.loads(value.stdout)
    assert reply["ok"],reply
    return reply.get("result")

query("project",operation="create",title="Lab B")
print("KICAD_ENGINE",pcb.GetBuildVersion())
base=[]
for code in ("N","D","PW"):
    for depth in (2,4):
        base.append((code+str(depth),[dict(action="package",value=code),dict(action="place"),dict(action="stack",layer=depth)]))
base.extend((name,[dict(action="plan",value=name)]) for name in ("Compact","Front"))
base.extend((name,[dict(action="fault",value=name)]) for name in ("Ground","Power","Open"))
for name,preview in base:
    print("KICAD_CASE",name)
    exported=query("pcb",operation="export",preview=preview)
    source=out/(name+".kicad_pcb")
    source.write_text(exported["document"],encoding="utf-8")
    b=pcb.LoadBoard(str(source))
    b.BuildConnectivity()
    if b.GetAreaCount():
        pcb.ZONE_FILLER(b).Fill(b.Zones())
    b.BuildConnectivity()
    reopened=out/(name+"-saved.kicad_pcb")
    pcb.SaveBoard(str(reopened),b)
    b=pcb.LoadBoard(str(reopened))
    report=out/(name+".txt")
    assert pcb.WriteDRCReport(b,str(report),pcb.EDA_UNITS_MILLIMETRES,True)
    data=report.read_text()
    print("KICAD_CHECK",name,b.GetCopperLayerCount(),len(b.GetFootprints()),exported["ok"])
    violations=re.findall(r"^\[([^\]]+)\]:",data,re.M)
    problem=[v for v in violations if v!="lib_footprint_issues"]
    print("PCB_DRC",name,problem,"library notices",len(violations)-len(problem))
    if problem: print(data[-1500:])
    if name=="Open": assert "unconnected_items" in problem,problem
    elif name in ("Ground","Power"):
        assert any(v in ("shorting_items","clearance") for v in problem),problem
        plane="Track [GND] on In1.Cu" if name=="Ground" else "Track [VCC] on In2.Cu"
        assert "Via [Y]" in data and plane in data and "actual 0.0000 mm" in data,data
    else: assert not problem and "Found 0 unconnected pads" in data,data
    imported=query("pcb",operation="import",preview=preview,document=reopened.read_text())
    print("KICAD_ROUNDTRIP",name,imported["matches"],imported["data"]["unsupported"])
    if not imported["matches"]:
        original=query("pcb",operation="import",preview=preview,document=exported["document"])
        for k,a in original["data"].items():
            if a!=imported["data"][k]:
                print("DIFF",k,str(a)[:180],str(imported["data"][k])[:180])
        assert imported["matches"]
    library=query("library",operation="review",format="kicad",document=reopened.read_text(),
                  info=dict(id="Board"+name,title="Board "+name))
    assert library["manifest"]["model"]["board"]==imported["data"]
    assert not library["report"]["shareable"] and "Inspection only" in library["manifest"]["gaps"]
    assert "original" not in library["manifest"]
    print("LIBRARY_KICAD_MAP",name,len(imported["data"]["pads"]))
    assert len(b.GetFootprints())==8
    assert b.GetCopperLayerCount()==(2 if name.endswith("2") else 4)
    assert exported["ok"]==(name not in ("Ground","Power","Open"))
print("PCB_METRICS",[(p["layout"]["route"],p["lengthMm"],p["viaCount"]) for p in query("pcb",operation="plans")])
print("KICAD_RUN_OK")
