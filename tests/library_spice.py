"""Compare only the fixed, repository-owned teaching fixture with ngspice."""
import json
from pathlib import Path
import re
import subprocess
from tempfile import TemporaryDirectory

with TemporaryDirectory() as directory:
    root=Path(directory)
    project=root/"transfer.mrlab"
    def run(tool,**request):
        raw=subprocess.check_output(["dotnet","src/Cli/bin/Debug/net10.0/Cli.dll",tool,project],
                                    input=json.dumps(request),text=True,timeout=20)
        result=json.loads(raw)
        assert result["ok"],result
        return result.get("result")

    run("project",operation="create")
    source=Path("fixtures/library/divider.cir").read_text()
    for version,ohms in enumerate((1000,1500),1):
        text=source.replace("IN OUT 1k",f"IN OUT {ohms}")
        request=dict(info=dict(id="Imported",title="Imported divider",version=version),
                     document=text,format="spice")
        draft=run("library",operation="review",**request)
        assert not draft["manifest"]["gaps"]
        run("library",operation="save",digest=draft["digest"],**request)
        result=run("library",operation="compare",key=f"Imported@{version}",other=f"Divider@{version}")
        assert result["left"]==result["right"] and result["changed"]==["packages"],result
        deck=root/"fixture.cir"
        deck.write_text("Library transfer check\n"+text+"""
Vstep vin 0 PULSE(0 5 0 1u 1u 100m 200m)
X1 vin out 0 stage
.tran 10u 50m 0 10u
.meas tran v5 FIND v(out) AT=5m
.end
""")
        output=subprocess.check_output(["ngspice","-n","-b",deck],text=True,timeout=10)
        volts=float(re.search(r"^v5\s*=\s*(\S+)",output,re.M).group(1))
        predicted=result["left"]["at5Ms"]
        print("LIBRARY_SPICE",ohms,"imported",predicted,"ngspice",volts,flush=True)
        assert abs(volts-predicted)<.002
