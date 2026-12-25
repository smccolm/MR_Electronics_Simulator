"""Compare a small mixed-mode reference against the declared three-region input."""
import json
from pathlib import Path
import subprocess
import tempfile

deck=Path("fixtures/logic/bridge.cir").resolve()
with tempfile.TemporaryDirectory() as folder:
    subprocess.run(["ngspice","-n","-b",str(deck)],cwd=folder,timeout=30,check=True)
    data=(Path(folder)/"threshold.dat").read_text().splitlines()

# The DAC is a measurement device for this test, not part of the digital simulation.
changes=[]
for line in data:
    t,analog,probe=map(float,line.split())
    state="0" if probe<1.25 else "1" if probe>3.75 else "X"
    if not changes or changes[-1][1]!=state:
        changes.append((round(t*1e9,4),state))
print("XSPICE_ADC_NS",changes,flush=True)
# Threshold crossings of the continuous PWL stimulus plus the explicit 1 ns ADC delay.
expected=[(0,"0"),(1801,"X"),(3001,"1"),(6001,"X"),(7201,"0"),
          (10002.6,"X"),(10005,"1"),(10029,"X"),(10031.4,"0")]
assert len(changes)==len(expected),changes
for (t,s),(want,bit) in zip(changes,expected):
    assert s==bit and abs(t-want)<=0.51,(t,s,want,bit)
Path("xspice-events.json").write_text(json.dumps(changes),encoding="ascii")
print("XSPICE_BRIDGE_OK")
