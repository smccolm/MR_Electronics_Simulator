"""Exercise real processes and the published stdio protocol on hosted Linux and Windows."""
import json
import os
import pathlib
import subprocess
import tempfile
import time

packaged = os.name == "nt"
root = pathlib.Path("lab").resolve()
cli = [root/"tools/cli/Cli.exe"] if packaged else ["dotnet", "src/Cli/bin/Debug/net10.0/Cli.dll"]
adapter = [root/"tools/mcp/Mcp.exe"] if packaged else ["dotnet", "src/Mcp/bin/Debug/net10.0/Mcp.dll"]
game = [root/"MRLab.exe"] if packaged else [os.environ["GODOT"], "--path", "src/GodotClient"]
counter = 0


def command(operation, file=None, **params):
    result = subprocess.run([*cli, "project", file or lab], input=json.dumps(dict(operation=operation, **params)),
                            text=True, capture_output=True, timeout=15)
    assert result.returncode in [0, 2], result.stderr
    return json.loads(result.stdout)


def rpc(method, params, notification=False):
    global counter
    counter += 1
    request = dict(jsonrpc="2.0", method=method, params=params)
    if not notification:
        request["id"] = counter
    print(json.dumps(request), file=mcp.stdin, flush=True)
    if notification:
        return
    while True:
        data = mcp.stdout.readline()
        assert data, "MCP server disconnected"
        answer = json.loads(data)
        if "id" in answer:
            assert answer["id"] == counter and "result" in answer, answer
            return answer["result"]


def tool(name, **args):
    reply = rpc("tools/call", dict(name="project_"+name, arguments=args))
    assert not reply.get("isError"), reply
    return json.loads(reply["content"][0]["text"])


def wait_for_marker(marker):
    for _ in range(300):
        if log.exists() and marker in log.read_text(encoding="utf-8", errors="replace"):
            return
        if app.poll() is not None:
            break
        time.sleep(.1)
    raise RuntimeError("Godot did not emit "+marker)


with tempfile.TemporaryDirectory() as tmp:
    folder = pathlib.Path(tmp)
    lab = folder/"shared lab.mrlab"
    log = folder/"godot.log"
    copy = folder/"manual.mrlab"
    made = command("create", title="Lab A   /   RC response")
    assert made["code"] == "CREATED", made
    pid = made["projectId"]
    base = dict(projectId=pid, baseRevision=0)
    assert command("save", **base)["code"] == "SAVED"
    copy.write_bytes(lab.read_bytes())
    initial_size = lab.stat().st_size
    edit = [dict(kind="set", target="R1", unit="ohm", value=1500)]
    reference = command("apply", file=copy, requestId="cli-first", edits=edit, **base)
    print("CLI_CREATE_SAVE_OK", flush=True)
    app = subprocess.Popen([*game, "--headless", "--log-file", log, "--",
                            "--lab-file", lab, "--session-test"])
    mcp = subprocess.Popen([*adapter, "--file", lab], stdin=subprocess.PIPE,
                           stdout=subprocess.PIPE, text=True, encoding="utf-8")
    try:
        info = rpc("initialize", dict(protocolVersion="2025-11-25", capabilities={},
                                     clientInfo=dict(name="workshop-test", version="1.0")))
        assert "tools" in info["capabilities"], info
        rpc("notifications/initialized", {}, True)
        tools = rpc("tools/list", {})["tools"]
        names = {x["name"] for x in tools}
        schema = next(t["inputSchema"] for t in tools if t["name"] == "project_edit")
        assert schema["properties"]["edits"]["type"] == "array" and "kind" in json.dumps(schema), schema
        assert all("project_"+x in names for x in ["create", "inspect", "compare", "edit", "undo", "redo", "save", "replay"]), names
        print("MCP_HANDSHAKE_OK", info["protocolVersion"], sorted(names), flush=True)
        # Release builds can buffer their Godot log until exit. Watch the
        # durable edit without opening a competing session during startup.
        # On Windows the path can briefly disappear during File.Replace.
        # Poll metadata so a Python file handle cannot hold up replacement.
        # The inspector waits for our undo after its first durable edit.
        for _ in range(300):
            if app.poll() is not None:
                raise RuntimeError("Godot stopped before the first shared edit")
            try:
                if lab.stat().st_size > initial_size:
                    break
            except (FileNotFoundError, PermissionError):
                pass
            time.sleep(.1)
        else:
            raise TimeoutError("No durable startup edit")
        assert len(json.loads(lab.read_text(encoding="utf-8"))["events"]) == 1
        visible = command("inspect")
        assert visible["ok"] and visible["revision"] == 1, visible
        fork = tool("save_as", projectId=pid, baseRevision=1, title="Independent study")
        assert fork["code"] == "SAVED_AS" and fork["projectId"] != pid
        assert command("inspect", file=folder/"Independent study.mrlab")["circuit"] == visible["circuit"]
        assert tool("inspect")["projectId"] == pid
        assert "firmware_lab" in names
        assert "computer_lab" in names
        def model(tool_name,**request):
            # Apply the exact same request twice to exercise journal idempotency
            # across the CLI, named pipe and independent stdio process.
            data=subprocess.run([*cli,tool_name,lab],input=json.dumps(request),text=True,capture_output=True,timeout=25)
            reply=rpc("tools/call",dict(name=tool_name+"_lab",arguments=dict(request=request)))
            assert data.returncode==0 and not reply.get("isError"),(data.stderr[-800:],data.stdout[:350],str(reply)[:350])
            result=json.loads(reply["content"][0]["text"])
            assert result==json.loads(data.stdout) and result["ok"],str(result)[:500]
            return result
        def firmware(**request):
            return model("firmware",**request)
        def computer(**request):
            return model("computer",**request)
        preview=computer(operation="preview",projectId=pid,revision=1,bit=3,outputBit=4,commands=[
            dict(action="example",name="Carry"),dict(action="step",count=2)])
        sample=preview["result"]["capture"]["current"]
        assert sample["edge"]==8 and sample["registers"]["a"]==16 and sample["slice"]["cout"]==1
        assert sample["slice"]["bit"]==3 and sample["latch"]["bit"]==4
        assert "computer" not in tool("inspect")["circuit"]
        print("COMPUTER_LIVE_PREVIEW_OK",flush=True)
        expr="out(15 + 1)"
        program=computer(operation="compile",source=expr)["result"]
        assert program["program"]["words"]==[0x010f,0x0201,0x0300,0x0400]
        assert program["info"]["map"][1]["at"]==dict(line=1,column=8,length=1)
        invalid=computer(operation="compile",source="out(missing)")["result"]["error"]
        assert invalid["code"]=="UNKNOWN_VARIABLE" and invalid["column"]==5
        trial=computer(operation="preview",projectId=pid,revision=1,bit=3,outputBit=4,commands=[
            dict(action="compile",source=expr),dict(action="seek",line=1,column=8)])
        at=trial["result"]["capture"]["current"]
        assert at["edge"]==8 and at["slice"]["cout"]==1 and at["registers"]["a"]==16
        assert "computer" not in tool("inspect")["circuit"]
        print("BYTE_LIVE_MAP_OK",flush=True)
        link=computer(operation="link",source="print(key())")["result"]
        assert link["program"]["revision"]==2 and link["image"]["client"]["map"][0]["address"]==link["image"]["clientStart"]
        assert computer(operation="link",source="out(999)")["result"]["error"]["code"]=="BYTE_RANGE"
        system=computer(operation="preview",projectId=pid,revision=1,commands=[
            dict(action="boot",source="print(key())"),dict(action="launch",name="Byte",text="Z")])["result"]
        assert system["capture"]["system"]["prompt"] and ">Z" in system["capture"]["current"]["display"]
        assert "computer" not in tool("inspect")["circuit"]
        print("OS_LIVE_PREVIEW_OK",flush=True)
        live=firmware(operation="preview",projectId=pid,revision=1,commands=[
            dict(action="build"),dict(action="break",file="main.s",line=6),dict(action="run")])
        assert live["result"]["capture"]["current"]["tick"]==3 and live["result"]["capture"]["stop"]=="BREAKPOINT"
        assert "firmware" not in tool("inspect")["circuit"]
        print("FIRMWARE_LIVE_PREVIEW_OK",flush=True)
        observed = tool("compare")
        for key in ["circuit", "comparison", "build", "canUndo", "canRedo"]:
            assert observed[key] == visible[key] == reference[key], key
        assert command("apply", requestId="stale", edits=edit, **base)["code"] == "REVISION_CONFLICT"
        assert tool("edit", requestId="ai-stale", edits=edit, preview=False, **base)["code"] == "REVISION_CONFLICT"
        assert tool("inspect")["revision"] == 1 and app.poll() is None
        print("LIVE_EQUIVALENCE_AND_STALE_REJECTION_OK", flush=True)
        undo = dict(baseRevision=1, projectId=pid, requestId="assistant-undo")
        restored = tool("undo", **undo)
        assert restored["revision"] == 2 and restored["build"]["r1Ohm"] == 1000, restored
        assert app.wait(timeout=30) == 0
        wait_for_marker("INSPECTOR_EDIT_OK")
        wait_for_marker("INSPECTOR_UNDO_OK")
        assert tool("undo", **undo) == restored
        assert tool("replay", atRevision=1)["circuit"] == reference["circuit"]
        print("MCP_UNDO_SEEN_BY_GODOT_AND_REPLAY_OK", flush=True)
        proposal = dict(projectId=pid, baseRevision=2, requestId="ai-demo", edits=edit)
        assert tool("edit", **proposal)["code"] == "PREVIEW"
        assert command("inspect")["revision"] == 2
        applied = tool("edit", **proposal, preview=False)
        assert applied["circuit"] == reference["circuit"] and applied["revision"] == 3
        assert tool("save", projectId=pid, baseRevision=3)["code"] == "SAVED"
        before = lab.read_bytes()
        subprocess.run([*cli, "index", folder], check=True, timeout=20)
        assert lab.read_bytes() == before
        print("MCP_EDIT_AND_CATALOGUE_OK", flush=True)

        example = json.loads(rpc("tools/call", dict(name="schematic_example", arguments={}))["content"][0]["text"])
        predicted = tool("edit", projectId=pid, baseRevision=3, requestId="example", edits=example)
        assert predicted["code"] == "PREVIEW" and predicted["schematic"]["issues"] == []
        assert tool("inspect")["revision"] == 3
        trial = subprocess.run([*game, "--headless", "--log-file", log, "--", "--lab-file", lab,
                                "--draw-test", "--test-project"], timeout=35)
        assert trial.returncode == 0, trial
        wait_for_marker("DRAW_SCOPE_OK")
        drawing = tool("inspect")
        assert not drawing["schematic"]["issues"], drawing["schematic"]
        assert drawing["schematic"] == predicted["schematic"]
        assert drawing["circuit"]["drawing"] == predicted["circuit"]["drawing"]
        rev = drawing["revision"]
        measured = json.loads(subprocess.check_output([*cli, "measure", lab, "--revision="+str(rev)], timeout=15))
        assistant = json.loads(rpc("tools/call", dict(name="schematic_measure", arguments={"revision":rev}))["content"][0]["text"])
        assert measured["result"] == assistant["result"]
        reading = measured["result"]
        assert abs(reading["dcB"] - 2.5) < 1e-5 and abs(reading["t63Ms"]-5) <= .05
        assert abs(reading["samples"][0]["b"]-1.580301) <= .005
        def metrics(r):
            print("MEASURE", r["engine"], "DC", r["dcB"], "t63_ms", r["t63Ms"],
                  "samples", [p["b"] for p in r["samples"]], "raw", r["points"], flush=True)
        metrics(reading)
        if not packaged:
            external = json.loads(subprocess.check_output([*cli, "measure", lab, "--spice"], timeout=35))["result"]
            metrics(external)
            assert abs(external["dcB"] - reading["dcB"]) < 1e-5
            for x, y in zip(external["samples"], reading["samples"]):
                assert abs(x["b"]-y["b"]) < .005
        edits = [dict(kind="focus", target="marker", member="R1.1"),
                 dict(kind="rate", target="R1", unit="ohm", value=1500)]
        change = dict(projectId=pid, baseRevision=rev, requestId="adjust-R1", edits=edits)
        assert tool("edit", **change)["code"] == "PREVIEW"
        assert tool("edit", **change, preview=False)["ok"]
        after = json.loads(rpc("tools/call",dict(name="schematic_measure",arguments={}))["content"][0]["text"])
        assert abs(after["result"]["dcB"]-2) < .00001
        assert abs(after["result"]["t63Ms"]-6) <= .06
        assert json.loads(subprocess.check_output([*cli, "measure", lab, "--revision="+str(rev)])) == measured
        print("DRAW_REPLAY_AND_ASSISTED_RERUN_OK", flush=True)
        projects = folder/"save-as"
        projects.mkdir()
        original = projects/"Original.mrlab"
        assert command("create", file=original, title="Save As trial")["ok"]
        trial_log = projects/"save-as.log"
        subprocess.run([*game, "--headless", "--log-file", trial_log, "--", "--lab-file",
                        original, "--project-test", "--test-project"], check=True, timeout=40)
        evidence = trial_log.read_text(encoding="utf-8", errors="replace")
        assert "PROJECT_SAVE_AS_OK" in evidence and "CAPACITOR_CYCLES_OK" in evidence, evidence
        first = command("inspect", file=original)
        second = command("inspect", file=projects/"Capacitor study.mrlab")
        assert first["projectId"] != second["projectId"] and second["canRedo"]
        assert first["circuit"] == second["circuit"] and second["assembly"]["matches"]
        print("PROJECT_SAVE_AS_AND_CAPACITOR_CYCLES_OK", flush=True)
        assert "FREE_BUILD_OK" in evidence and "PART_CATALOGUE_OK" in evidence, evidence
        stock = json.loads(rpc("tools/call", dict(name="part_catalogue", arguments={"query": "14 pin"}))["content"][0]["text"])
        assert len(stock) >= 14 and any(p["number"] == "SN74HC00N" and p["pins"][13]["name"] == "VCC" for p in stock)
        for code, placeable, simulated in [("NE555P", True, True), ("SC56-11EWA", True, True), ("CD4026BE", True, True), ("ATMEGA328P-PU", True, False), ("DRV8825", False, False)]:
            record, = json.loads(rpc("tools/call", dict(name="part_catalogue", arguments={"query": code.lower()}))["content"][0]["text"])
            assert record["number"] == code and record["placeable"] == placeable and record["simulated"] == simulated
        parts = command("inspect", file=projects/"Parts trial.mrlab")["circuit"]["board"]["seats"]
        assert parts["U1"]["package"]["turns"] == 2 and parts["S1"]["package"]["pressed"]
        assert len(parts) == 5 and all(p["package"]["version"] == 1 for p in parts.values())
        print("PART_CATALOGUE_OK", flush=True)
        assert "POWER_PANEL_OK" in evidence, evidence
        assert "LIVE_SCOPE_OK" in evidence and "GENERATE_DRAWING_OK" in evidence and "SYNC_BOARD_OK" in evidence, evidence
        assert "LINKED_BOARDS_OK" in evidence, evidence
        saved_link = projects/"Linked stages.mrlab"
        links = command("boards", file=saved_link)
        assert not links["linked"]["network"]["issues"]
        assert links["circuit"]["boards"]["active"] == "B"
        assert all(link["continuous"] for link in links["linked"]["connections"])
        result = json.loads(subprocess.check_output([*cli, "measure", saved_link, "--assembly"], timeout=20))["result"]
        assert abs(result["dcB"] - 1) < .00001 and result["channelB"] == "B/OUT"
        print("LINKED_BOARDS_OK", flush=True)
        assert "MODULE_LIBRARY_OK" in evidence, evidence
        def check_detached_modules():
            copies = projects/"Module copies.mrlab"
            imported = command("inspect", file=copies)["circuit"]["boards"]
            assert imported["modules"]["Pair@5"]["pin"]["projectId"] == links["projectId"]
            assert imported["modules"]["Stage@1"]["pin"]["key"] == "Stage@1"
            assert len(imported["others"]) == 3
            detached = folder/"detached"
            detached.mkdir()
            portable = detached/"Copy.mrlab"
            portable.write_bytes(copies.read_bytes())
            reading = json.loads(subprocess.check_output([*cli, "measure", portable, "--assembly"], timeout=20))["result"]
            assert abs(reading["dcA"]-2)<1e-6 and abs(reading["dcB"]-1)<1e-6
            print("MODULE_LIBRARY_OK", flush=True)
        check_detached_modules()
        power = command("inspect", file=projects/"Power test.mrlab")
        saved_power = command("inspect", file=projects/"Power copy.mrlab")
        assert power["projectId"] != saved_power["projectId"] and power["circuit"] == saved_power["circuit"]
        assert power["assembly"]["actual"]["power"][0]["amps"] == .25
        assert power["assembly"]["actual"]["power"][1]["mode"] == "OFF"
        print("POWER_PANEL_OK", flush=True)
        divider = projects/"Free divider.mrlab"
        free = command("inspect", file=divider)
        copy = command("inspect", file=projects/"Divider copy.mrlab")
        assert free["projectId"] != copy["projectId"] and free["circuit"] == copy["circuit"]
        assert not free["assembly"]["hasDrawing"] and not free["assembly"]["actual"]["issues"]
        assert not free["circuit"]["drawing"]["symbols"]
        assert free["circuit"]["board"]["seats"]["J2"]["color"] == "9556d8"
        for board in (divider, projects/"Divider copy.mrlab"):
            scope = json.loads(subprocess.check_output([*cli, "measure", board, "--assembly"], timeout=20))["result"]
            assert abs(scope["dcB"] - 2.5) < .00001
        current = tool("inspect")
        preview = tool("edit", projectId=pid, baseRevision=current["revision"], requestId="board-first",
                       edits=[dict(kind="addPart", target="R99", member="resistor", value=220, unit="ohm",
                                   first="H20", second="H24"),
                              dict(kind="jumper", target="J99", first="I20", second="N14", color="#1256ff"),
                              dict(kind="recolor", target="J99", color="f8104b")])
        assert preview["code"] == "PREVIEW", preview
        assert preview["circuit"]["board"]["seats"]["J99"]["color"] == "f8104b"
        assert preview["circuit"]["board"]["seats"]["R99"]["value"] == 220
        assert tool("inspect")["revision"] == current["revision"]
        ps = tool("edit", projectId=pid, baseRevision=current["revision"], requestId="power-preview",
                  edits=[dict(kind="addSupply",target="PS1",first="H22",second="H27"),
                         dict(kind="power",target="PS1",member="volts",value=3),
                         dict(kind="power",target="PS1",member="on")])
        assert ps["code"] == "PREVIEW" and ps["assembly"]["actual"]["power"][0]["volts"] == 3, ps
        assert tool("inspect")["revision"] == current["revision"]
        print("FREE_BUILD_REPLAY_OK", flush=True)
        # Assemble the same schematic using visible Godot controls and a
        # separate CLI/MCP journal. Compare the resulting pin partitions.
        ui_file = folder/"Visible controls.mrlab"
        ui_log = folder/"assembly.log"
        assert command("create", file=ui_file, title="Lab A   /   RC assembly")["ok"]
        result = subprocess.run([*game, "--headless", "--log-file", ui_log, "--",
                                 "--lab-file", ui_file, "--assembly-test", "--test-project"], timeout=40)
        evidence = ui_log.read_text(encoding="utf-8", errors="replace")
        print(evidence)
        assert result.returncode == 0 and "ASSEMBLY_INPUT_OK" in evidence and "BLUEPRINT_AND_REPAIR_OK" in evidence
        assert "BUILD_DOCK_OK" in evidence and "COMPONENT_HOVER_OK" in evidence
        ui = command("inspect", file=ui_file)
        assert ui["assembly"]["matches"] and ui["camera"]["tilt"] == 90
        markers = [json.loads(s.split("PHYSICAL_CAPTURE ")[1]) for s in evidence.splitlines() if "PHYSICAL_CAPTURE " in s]
        assert len(markers) == 3

        def physical(name, **args):
            reply = rpc("tools/call", dict(name="assembly_"+name, arguments=args))
            assert not reply.get("isError"), reply
            return json.loads(reply["content"][0]["text"])

        def apply_edits(head, edits, tag):
            r = command("apply", projectId=pid, baseRevision=head["revision"], requestId=tag, edits=edits)
            assert r["ok"], r
            return r

        def measure_and_compare(head, mark):
            actual = physical("measure")["result"]
            cli_result = json.loads(subprocess.check_output([*cli, "measure", lab, "--assembly"], timeout=20))["result"]
            assert actual == cli_result
            drawing_result = json.loads(subprocess.check_output([*cli, "measure", lab], timeout=15))["result"]
            assert abs(drawing_result["dcB"]-2.5)<1e-6
            original = command("replay", file=ui_file, atRevision=mark["revision"])
            assert head["assembly"] == original["assembly"]
            assert abs(actual["dcB"]-mark["dcB"])<1e-6
            assert abs(actual["samples"][0]["b"]-mark["v5"])<1e-6
            assert abs(actual["t63Ms"]-mark["t63Ms"])<1e-6
            assert head["assembly"]["matches"] == mark["connected"]

        restored = tool("undo", projectId=pid, baseRevision=rev+1, requestId="undo-adjustment")
        plan = physical("plan", projectId=pid, baseRevision=restored["revision"])
        assert plan["proposal"]["complete"] and plan["assembly"]["matches"] is False
        healthy = apply_edits(restored,plan["proposal"]["edits"],"initial-bench")
        measure_and_compare(healthy,markers[0])
        base = dict(projectId=pid,baseRevision=healthy["revision"])
        generated = physical("generate",**base)
        assert generated == command("generate",**base)
        draft = generated["draft"]
        assert not draft["changes"] and len(draft["paths"]) == 3
        proposed = tool("edit",**base,requestId="drawing-preview",edits=[draft["edit"]],preview=True)
        assert proposed["assembly"]["matches"] and proposed["circuit"]["drawing"] == draft["sheet"]
        assert command("inspect")["revision"] == healthy["revision"]
        print("DRAWING_CLI_MCP_OK", flush=True)
        assert physical("boards") == command("boards")
        def modules(**args):
            response = rpc("tools/call", dict(name="module_library", arguments=args))
            assert not response.get("isError"), response
            assert json.loads(response["content"][0]["text"]) == command("modules", modules=args)
            return json.loads(response["content"][0]["text"])["modules"]
        kit = modules(action="search", scope="kits", query="lowpass capacitor")["items"][0]
        module_preview = modules(action="preview", token=kit["token"], instance="Example")["preview"]
        assert module_preview["destinations"] == ["Example"] and len(module_preview["ports"]) == 3
        review = physical("synchronize",**base)
        assert review == command("synchronize",**base)
        assert not review["sync"]["toBoard"]["steps"] and not review["sync"]["toDrawing"]["steps"]
        assert review["revision"] == healthy["revision"]
        print("SYNC_CLI_MCP_OK",flush=True)
        scope_request = dict(ticks=12500, edge="A-", start=500, length=2)
        live = json.loads(subprocess.check_output([*cli,"scope",lab],input=json.dumps(scope_request),text=True,timeout=15))
        via_mcp = rpc("tools/call",dict(name="live_scope",arguments={"request":scope_request}))
        assert live["ok"] and live == json.loads(via_mcp["content"][0]["text"]), live
        assert live["result"]["frame"]["startTick"] == 7500 and .90 < live["rows"][0]["b"] < .93
        head = live["result"]["frame"]["head"]
        assert head["leds"] == [] and abs(head["a"] - 5) < 1e-6 and 2.47 < head["b"] < 2.50, head
        print("LIVE_SCOPE_CLI_MCP_OK", flush=True)
        defect = apply_edits(healthy,[dict(kind="jumper",target="J1",first="B11",second="C12")],"misplace")
        measure_and_compare(defect,markers[1])
        updated_sync = physical("synchronize",projectId=pid,baseRevision=defect["revision"])
        board_edits = updated_sync["sync"]["toBoard"]["edits"]
        assert board_edits and tool("edit",projectId=pid,baseRevision=defect["revision"],
                                    requestId="review-routing",edits=board_edits,preview=True)["assembly"]["matches"]
        blueprint = physical("blueprint",projectId=pid,baseRevision=defect["revision"])
        assert blueprint == command("blueprint",projectId=pid,baseRevision=defect["revision"])
        assert blueprint["proposal"]["preview"] == plan["proposal"]["preview"] and not blueprint["proposal"]["edits"]
        pending = physical("plan",projectId=pid,baseRevision=defect["revision"])
        moved = apply_edits(defect,[dict(kind="fit",target="R2",first="E12",second="N15"),
            *[dict(kind="clamp",target=k) for k in ["R2","R1","C1"]],dict(kind="keepBuild",target="lesson")],"manual-adjustment")
        refused = tool("edit",projectId=pid,baseRevision=defect["revision"],requestId="outdated-repair",
                       edits=pending["proposal"]["edits"],preview=False)
        assert refused["code"] == "REVISION_CONFLICT"
        refused_sync = tool("edit",projectId=pid,baseRevision=defect["revision"],requestId="old-sync",
                            edits=board_edits,preview=False)
        assert refused_sync["code"] == "REVISION_CONFLICT"
        updated = command("plan",projectId=pid,baseRevision=moved["revision"])
        repair = updated["proposal"]["edits"]
        assert len(repair) == 1 and repair[0]["target"] == "J1"
        fine = tool("edit",projectId=pid,baseRevision=moved["revision"],requestId="repaired",edits=repair,preview=False)
        measure_and_compare(fine,markers[2])
        assert fine["circuit"]["board"] == ui["circuit"]["board"]
        assert fine["circuit"]["exerciseCopy"] == ui["circuit"]["exerciseCopy"]
        old = apply_edits(fine,[dict(kind="recallBuild",target="lesson")],"restore-exercise")
        assert old["assembly"] == moved["assembly"]
        print("PHYSICAL_PARITY_AND_REPLAN_OK", flush=True)
        resume_log = folder/"resume.log"
        opened = subprocess.run([*game, "--headless", "--log-file", resume_log, "--", "--lab-file",
                                 ui_file, "--resume-test", "--test-project"], timeout=30)
        assert opened.returncode == 0 and "REOPEN_AND_EDIT_OK" in resume_log.read_text(encoding="utf-8",errors="replace")
        after = command("inspect", file=ui_file)
        assert after["revision"] == ui["revision"]+2 and after["circuit"] == ui["circuit"]
        assert after["camera"] == ui["camera"]

        for filename, title, is_open in [("Loaded-RC", "Lab A   /   Loaded RC", False),
                                         ("Open-load", "Lab A   /   Open load", True)]:
            if packaged:
                dest = root/"examples"/(filename+".mrlab")
                for guide in ("START-HERE.txt","examples/divider.cir","guides/drawing.md","guides/assembly.md","guides/figures/assembly.jpg",
                              "guides/instruments.md","guides/m4-results.md","guides/figures/rack.jpg",
                              "guides/logic.md","guides/m5-results.md","guides/figures/logic.jpg",
                              "guides/computer.md","guides/bench8-isa.md","guides/m9-results.md","examples/Carry.ps1",
                              "guides/compiler.md","guides/compiler-results.md","examples/Byte.ps1",
                              "guides/system.md","guides/system-abi.md","guides/system-results.md","examples/Bench-OS.ps1",
                              "guides/bench-os.asm","guides/bench-leaf.asm","guides/figures/system.jpg",
                              "guides/figures/os-landing.jpg","guides/figures/os-fault.jpg",
                              "guides/figures/compiler.jpg","guides/figures/byte-counter.jpg","guides/figures/compiler-error.jpg",
                              "guides/figures/computer.jpg","guides/figures/monitor.jpg","guides/figures/output-latch.jpg",
                              "guides/figures/carry-fault.jpg","GODOT-LICENSE.txt","GODOT-COPYRIGHT.txt",
                              "guides/firmware.md","guides/m8-results.md","guides/figures/firmware.jpg",
                              "guides/figures/interrupt.jpg","guides/figures/diagnostics.jpg","LICENSE.wasmtime.txt","examples/Blink.ps1",
                              "guides/library.md","guides/m7-results.md","guides/m7-benchmark.csv","guides/figures/library.jpg",
                              "guides/figures/variants.jpg","guides/figures/review.jpg",
                              "guides/pcb.md","guides/m6-results.md","guides/figures/pcb.jpg",
                              "guides/figures/package.jpg","guides/figures/section.jpg","guides/figures/routes.jpg"):
                    assert (root/guide).stat().st_size > 0
            else:
                dest = folder/(filename+".mrlab")
                new = command("create",file=dest,title=title,source="Workshop / Lab A",tags=["RC",filename])
                changes = example + plan["proposal"]["edits"]
                if is_open:
                    changes += [dict(kind="jumper",target="J1",first="B11",second="C12"),
                                dict(kind="keepBuild",target="lesson")]
                assert command("apply",file=dest,projectId=new["projectId"],baseRevision=0,requestId="starter",
                               edits=changes)["ok"]
            check = command("inspect",file=dest)
            assert check["assembly"]["matches"] == (not is_open)
            reading = json.loads(subprocess.check_output([*cli,"measure",dest,"--assembly"]))["result"]
            assert abs(reading["dcB"]-(5 if is_open else 2.5))<1e-6
            if not packaged and os.environ.get("EXAMPLE_DIR"):
                directory = pathlib.Path(os.environ["EXAMPLE_DIR"])
                directory.mkdir(parents=True,exist_ok=True)
                (directory/dest.name).write_bytes(dest.read_bytes())
        # A portable, preloaded Lab C. Windows must replay the Linux journal
        # and reproduce the same hardware, ROM, terminal and selected edge.
        if packaged:
            bench8=root/"examples"/"Bench-8.mrlab"
        else:
            directory=pathlib.Path(os.environ.get("EXAMPLE_DIR",str(folder/"generated")))
            directory.mkdir(parents=True,exist_ok=True)
            bench8=directory/"Bench-8.mrlab"
            fresh=command("create",file=bench8,title="Lab C   /   Bench-8",tags=["CPU","logic"],source="Workshop / Lab C")
            batch=[dict(action="example",name="Carry"),dict(action="run"),dict(action="cursor",edge=8),dict(action="store",slot=1),
                   dict(action="example",name="Monitor"),dict(action="keys",text="WA>WB<P"),dict(action="run",count=256),dict(action="store",slot=2),
                   dict(action="example",name="Landing"),dict(action="keys",text="AA"),dict(action="run"),dict(action="store",slot=3),
                   dict(action="recall",slot=1)]
            ready=command("apply",file=bench8,baseRevision=0,projectId=fresh["projectId"],requestId="bench8-blueprints",
                          edits=[dict(kind="computer",target="workspace",cpu=cmd) for cmd in batch])
            assert ready["ok"],str(ready)[:300]
        saved_cpu=json.loads(subprocess.check_output([*cli,"computer",bench8,"{}"],text=True,timeout=20))
        assert saved_cpu["result"]["capture"]["cursor"]["edge"]==8
        assert saved_cpu["result"]["capture"]["outputs"][0]["after"]==16
        for number,screen,lamps in [(2,">ABA",65),(3,"4",4)]:
            proposal=dict(operation="preview",projectId=saved_cpu["projectId"],revision=saved_cpu["revision"],
                          commands=[dict(action="recall",slot=number)])
            trial=json.loads(subprocess.check_output([*cli,"computer",bench8],input=json.dumps(proposal),text=True,timeout=20))
            at=trial["result"]["capture"]["current"]
            assert at["display"].strip()==screen and at["registers"]["leds"]==lamps
        print("BENCH8_PORTABLE_OK",flush=True)
        if packaged:
            compiler_file=root/"examples"/"Byte.mrlab"
        else:
            compiler_file=directory/"Byte.mrlab"
            fresh=command("create",file=compiler_file,title="Byte compiler",tags=["CPU","Byte"],source="Workshop / Compiler")
            batch=[dict(action="example",name="Carry",language="byte"),dict(action="run"),
                   dict(action="seek",line=1,column=8),dict(action="store",slot=1),
                   dict(action="example",name="Counter",language="byte"),dict(action="run"),dict(action="store",slot=2),
                   dict(action="example",name="Echo",language="byte"),dict(action="keys",text="HI"),dict(action="run"),
                   dict(action="store",slot=3),dict(action="recall",slot=1)]
            ready=command("apply",file=compiler_file,baseRevision=0,projectId=fresh["projectId"],requestId="compiler-blueprints",
                          edits=[dict(kind="computer",target="workspace",cpu=cmd) for cmd in batch])
            assert ready["ok"],str(ready)[:300]
        saved=json.loads(subprocess.check_output([*cli,"computer",compiler_file,"{}"],text=True,timeout=20))
        assert saved["result"]["capture"]["cursor"]["edge"]==8
        for slot,screen,stop in [(1,"","HALT"),(2,"01234567","HALT"),(3,"HI","WAIT_KEY")]:
            query=dict(operation="preview",projectId=saved["projectId"],revision=saved["revision"],
                       commands=[dict(action="recall",slot=slot)])
            restored=json.loads(subprocess.check_output([*cli,"computer",compiler_file],input=json.dumps(query),text=True,timeout=20))
            page=restored["result"]["page"]
            assert page["language"]=="byte" and page["live"]["board"]["compiled"]["source"]==page["source"]
            assert page["live"]["stop"]==stop and restored["result"]["capture"]["current"]["display"].strip()==screen
        print("BYTE_PORTABLE_OK",flush=True)
        if packaged:
            system_file=root/"examples"/"Bench-OS.mrlab"
        else:
            system_file=directory/"Bench-OS.mrlab"
            init=command("create",file=system_file,title="Bench OS",tags=["CPU","OS"],source="Workshop / System")
            steps=[dict(action="example",name="Carry"),dict(action="run"),dict(action="cursor",edge=8),
                   dict(action="boot"),dict(action="launch",name="Echo",text="Z"),
                   dict(action="launch",name="Byte"),dict(action="store",slot=1),
                   dict(action="launch",name="Landing",text="AA"),dict(action="store",slot=2),
                   dict(action="reboot"),dict(action="launch",name="Overflow"),dict(action="store",slot=3),
                   dict(action="recall",slot=1)]
            ready=command("apply",file=system_file,baseRevision=0,projectId=init["projectId"],requestId="system-slots",
                          edits=[dict(kind="computer",target="workspace",cpu=step) for step in steps])
            assert ready["ok"],str(ready)[:310]
        saved=json.loads(subprocess.check_output([*cli,"computer",system_file,"{}"],text=True,timeout=20))
        assert saved["result"]["capture"]["system"]["prompt"]
        for slot,app_name,stop,depth in [(1,"Shell","WAIT_KEY",1),(2,"Landing","WAIT_KEY",1),(3,"Overflow","STACK_OVERFLOW",8)]:
            query=dict(operation="preview",projectId=saved["projectId"],revision=saved["revision"],commands=[dict(action="recall",slot=slot)])
            cap=json.loads(subprocess.check_output([*cli,"computer",system_file],input=json.dumps(query),text=True,timeout=20))["result"]["capture"]
            assert cap["system"]["program"]==app_name and cap["stop"]==stop and len(cap["system"]["frames"])==depth,(slot,cap["stop"],cap["system"]["program"])
        print("OS_PORTABLE_OK",flush=True)
        print("BUNDLED_EXERCISES_OK", flush=True)

        def instruments(**request):
            res = subprocess.run([*cli,"instruments",lab],input=json.dumps(request),text=True,
                                 capture_output=True,timeout=20)
            return json.loads(res.stdout)

        def instrument_tool(**request):
            reply = rpc("tools/call",dict(name="instrument_study",arguments=dict(request=request)))
            assert not reply.get("isError"), reply
            return json.loads(reply["content"][0]["text"])

        assert "instrument_study" in names
        fixed_study=instrument_tool(operation="run",setup=dict(target="assembly"),revision=fine["revision"],save=True)
        open_study=instruments(operation="run",setup=dict(target="assembly"),revision=old["revision"],
                               save=True,baseline=fixed_study["record"])
        assert fixed_study["result"]["revision"]==fine["revision"]
        assert 2.4 < open_study["comparison"]["deltaB"] < 2.5
        assert open_study["comparison"]["before"]==fine["revision"]
        assert open_study["comparison"]["after"]==old["revision"]
        assert instruments(operation="replay",id=fixed_study["record"])["result"]==fixed_study["result"]
        presets = instrument_tool(operation="presets")["setups"]
        assert len(presets) == 8
        settings = next(s for s in presets if s["target"]=="filter")
        settings["hypothesis"]="Removing C1 makes B follow A."
        before = instrument_tool(operation="run",setup=settings,save=True,projectId=pid)
        assert before["ok"] and before["result"]["revision"]==old["revision"], before
        assert abs(before["result"]["a"]["hz"]-128)<1e-6
        again = instruments(operation="read",id=before["record"])
        assert again["result"] == before["result"]
        settings["fault"]="missingCap"
        changed = instruments(operation="run",setup=settings,save=True,baseline=before["record"])
        assert changed["comparison"]["deltaVpp"]>0.2
        assert changed["result"]["diagnosis"]["finding"]=="No filtering detected"
        after_run=instrument_tool(operation="replay",id=changed["record"])
        assert after_run["result"]==changed["result"]
        assert instrument_tool(operation="compare",id=changed["record"])["comparison"]==changed["comparison"]
        raw=instrument_tool(operation="samples",id=changed["record"],start=64,length=2)["rows"]
        assert len(raw)==2 and abs(raw[0]["a"]-1)<1e-7 and abs(raw[0]["b"]-1)<1e-7
        cursor=instrument_tool(operation="cursor",id=before["record"],timeMs=1.953125)
        assert abs(cursor["a"]-1)<1e-8
        assert instruments(operation="cursor",id=before["record"],timeMs=200)["code"]=="OUTSIDE_RECORD"
        spectrum=instruments(operation="spectrum",id=before["record"],start=8,length=1)["rows"][0]
        assert abs(spectrum["hz"]-128)<1e-8 and abs(spectrum["volts"]-1)<1e-8
        exported=instrument_tool(operation="export",id=before["record"])
        path=pathlib.Path(str(lab)+".studies")/exported["csv"]
        csv_rows=path.read_text(encoding="utf-8").splitlines()
        assert len(csv_rows)==2049 and csv_rows[0].endswith("source_mA,terminal_V")
        assert csv_rows[1].startswith(pid+",") and abs(float(csv_rows[65].split(",")[5])-1)<1e-7
        assert instruments(operation="read",id="../escape")["code"]=="INVALID_RECORD_ID"
        assert instrument_tool(operation="run",setup=dict(target="assembly"))["result"]["diagnosis"]["finding"]=="Open connection"
        assert instrument_tool(operation="run").get("code")=="TARGET_REQUIRED"
        assert instruments(operation="sweep",setup={},axis="frequency",values=[64,128]).get("code")=="INVALID_JSON"
        points=instrument_tool(operation="sweep",setup=dict(target="filter"),axis="frequency",values=[64,128,256])["points"]
        assert points[0]["vpp"]>points[1]["vpp"]>points[2]["vpp"]
        assert command("inspect")["revision"]==old["revision"]
        if not packaged:
            # Same sine drive, an independent ngspice operating point per frequency.
            import math
            deck=folder/"filter.cir"
            deck.write_text("""M4 low-pass reference
Vin a 0 AC 1
R1 a b 1k
C1 b 0 1u
.control
set wr_singlescale
set numdgt=15
ac lin 3 64 192
wrdata filter.dat mag(v(b))
quit
.endc
.end
""",encoding="ascii")
            subprocess.run(["ngspice","-n","-b",deck.name],cwd=folder,check=True,timeout=15)
            for row in (folder/"filter.dat").read_text(encoding="ascii").splitlines():
                hz,reference=map(float,row.split())
                expected=1/math.sqrt(1+(math.tau*hz*.001)**2)
                assert abs(expected-reference)<1e-8
                for rate in [32768,131072]:
                    setup=dict(target="filter",drive=dict(hz=hz),rate=rate,count=rate//16)
                    snap=instruments(operation="run",setup=setup,save=True)
                    length=min(512,math.ceil(2*rate/hz))
                    tail=instruments(operation="samples",id=snap["record"],start=rate//16-length,length=length)["rows"]
                    # Measure one full steady cycle at both sample rates.
                    if length<math.ceil(rate/hz):
                        start=rate//16-math.ceil(rate/hz)
                        tail=[point for p in range(start,rate//16,512)
                              for point in instruments(operation="samples",id=snap["record"],start=p,length=512)["rows"]]
                    gain=(max(t["b"] for t in tail)-min(t["b"] for t in tail))/2
                    print("RACK_GAIN",hz,rate,reference,gain,abs(reference-gain),flush=True)
                    assert abs(reference-gain)<(0.007 if rate==32768 else 0.002)
        print("INSTRUMENT_ARCHIVE_CLI_MCP_OK",flush=True)
        rack_file=folder/"Instrument trial.mrlab"
        rack_log=folder/"rack.log"
        assert command("create", file=rack_file, title="Signal lab")["ok"]
        trial=subprocess.run([*game,"--headless","--log-file",rack_log,"--","--rack-test",
                              "--test-project","--lab-file",rack_file],timeout=45)
        report=rack_log.read_text(encoding="utf-8",errors="replace")
        print(report,flush=True)
        assert trial.returncode==0 and "RACK_INPUT_OK" in report
        folder_data=pathlib.Path(str(rack_file)+".studies")
        records=[json.loads(p.read_text(encoding="utf-8")) for p in folder_data.glob("*.json")]
        assert len(records)==6, len(records)
        snap=next(r for r in records if r.get("baseline"))
        assert snap["data"]["setup"]["hypothesis"]=="Without C1 the output follows the input."
        assert snap["data"]["diagnosis"]["finding"]=="No filtering detected"
        assert any(r["id"]==snap["baseline"] for r in records)
        rows=next(folder_data.glob("*.csv")).read_text(encoding="utf-8").splitlines()
        assert len(rows)==2049 and rows[1].split(",")[2]==snap["id"]
        for i,row in enumerate(rows[1:]):
            assert float(row.split(",")[6])==snap["data"]["raw"]["b"][i]
        # An individual capture remains readable when copied without its baseline.
        separate=folder/"single study.mrlab"
        separate.write_bytes(rack_file.read_bytes())
        detached=pathlib.Path(str(separate)+".studies")
        detached.mkdir()
        one=next(folder_data.glob("*-"+snap["id"]+".json"))
        (detached/one.name).write_bytes(one.read_bytes())
        data=subprocess.check_output([*cli,"instruments",separate],text=True,timeout=10,
                                     input=json.dumps(dict(operation="read",id=snap["id"])))
        restored=json.loads(data)
        assert restored["ok"] and restored["warning"]=="BASELINE_MISSING"
        print("RACK_RAW_AND_CSV_OK",flush=True)

        def logic(**request):
            data=subprocess.check_output([*cli,"logic",lab],input=json.dumps(request),text=True,timeout=20)
            reply=rpc("tools/call",dict(name="logic_lab",arguments=dict(request=request)))
            assert not reply.get("isError"),reply
            result=json.loads(reply["content"][0]["text"])
            assert result==json.loads(data) and result["ok"],result
            return result["result"]

        assert "logic_lab" in names
        names_digital=logic(operation="catalog")["kits"]
        assert "Full" in names_digital and "Register" in names_digital
        for block,n in [("Xor",4),("Half",4),("Full",8)]:
            table=logic(operation="table",page=dict(module=block))
            assert len(table["rows"])==n
            for row in table["rows"]:
                ones=row["inputs"].count("1")
                assert row["outputs"]==str(ones%2)+("" if block=="Xor" else str(ones//2))
        signals=logic(operation="bridge",record=before["record"],channel="a",low=-0.3,high=0.3,
                      timeNs=1953125)
        assert signals["sample"]=="1" and signals["measuredRevision"]==old["revision"]
        with_points=logic(operation="bridge",points=[dict(ns=t,volts=v) for t,v in
            [(0,0),(1000,0),(4000,3),(5000,3),(8000,0),(10000,0),(10006,3),(10026,3),(10032,0),(11000,0)]])
        if not packaged:
            adc=json.loads(pathlib.Path("xspice-events.json").read_text())
            assert len(adc)==len(with_points["events"])
            for (time_ns,bit),edge in zip(adc,with_points["events"]):
                assert bit==edge["value"] and abs(time_ns-edge["ns"])<=1.01,(edge,time_ns)
            print("LOGIC_XSPICE_MATCH_OK",flush=True)
        page=dict(module="Parity",probe="Y",vectors=[dict(ns=0,bits="000",expect="0"),
                  dict(ns=40,bits="111",expect="1")])
        proposal=[dict(kind="defineLogic",target="Parity",text="A ^ B ^ C"),
                  dict(kind="logic",target="workspace",logic=page)]
        preview=tool("edit",projectId=pid,baseRevision=old["revision"],edits=proposal,requestId="digital-preview")
        assert preview["ok"] and preview["circuit"]["digital"]["module"]=="Parity"
        assert "Parity" not in logic(operation="catalog")["custom"]
        written=tool("edit",projectId=pid,baseRevision=old["revision"],edits=proposal,requestId="digital-commit",preview=False)
        assert written["ok"] and written["circuit"]["board"]==old["circuit"]["board"]
        parity=logic(operation="run",timeNs=50)
        assert parity["sample"]["Y"]=="1" and all(v["passed"] for v in parity["samples"])
        assert logic(operation="run",revision=written["revision"],timeNs=50)==parity
        rolled=tool("undo",projectId=pid,baseRevision=written["revision"],requestId="digital-undo")
        assert rolled["circuit"]==old["circuit"]
        assert logic(operation="run",revision=written["revision"],timeNs=50)==parity
        print("LOGIC_MCP_REPLAY_OK",flush=True)
        assert {"pcb_lab","pcb_view"} <= names
        def pcb(**request):
            data=subprocess.check_output([*cli,"pcb",lab],input=json.dumps(request),text=True,timeout=15)
            reply=rpc("tools/call",dict(name="pcb_lab",arguments=dict(request=request)))
            assert not reply.get("isError"),reply
            result=json.loads(reply["content"][0]["text"])
            assert result==json.loads(data) and result["ok"],result
            return result["result"]
        baseline=pcb()
        assert baseline["check"]["ok"] and "VY" in baseline["check"]["path"]
        assert all(p["allowed"] for p in pcb(operation="plans"))
        doc=pcb(operation="export")["document"]
        assert pcb(operation="import",document=doc)["matches"]
        unsupported=pcb(operation="import",document=doc.replace("(paper", '(image "ignored") (paper'))
        assert not unsupported["matches"] and "kicad_pcb/image" in unsupported["data"]["unsupported"]
        start=rolled["revision"]
        v=dict(mode="Stack",net="Y",visible=13,turns=2,back=True,gap=100)
        response=rpc("tools/call",dict(name="pcb_view",arguments=dict(projectId=pid,baseRevision=start,view=v,bookmark="A")))
        assert json.loads(response["content"][0]["text"])["revision"]==start
        assert pcb()["board"]==baseline["board"]
        short=[dict(kind="pcb",target="U1",boardEdit=dict(action="fault",value="Ground"))]
        fault=tool("edit",projectId=pid,baseRevision=start,edits=short,preview=False,requestId="pcb-short")
        assert fault["ok"]
        result=pcb()
        assert result["views"]["current"]["visible"]==13 and not result["check"]["ok"]
        assert result["check"]["issues"][0]["code"]=="PLANE_SHORT" and "verifiedOutput" not in result
        assert tool("undo",projectId=pid,baseRevision=fault["revision"],requestId="pcb-undo")["ok"]
        assert pcb()["check"]["ok"] and not pcb(revision=fault["revision"])["check"]["ok"]
        assert pcb(preview=[dict(action="package",value="PW")])["check"]["placed"] is False
        print("PCB_CLI_MCP_OK",flush=True)
        assert "library_lab" in names
        def library(**request):
            data=subprocess.check_output([*cli,"library",lab],input=json.dumps(request),text=True,timeout=15)
            reply=rpc("tools/call",dict(name="library_lab",arguments=dict(request=request)))
            assert not reply.get("isError"),reply
            result=json.loads(reply["content"][0]["text"])
            assert result==json.loads(data) and result["ok"],result
            return result["result"]
        assert library(filter=dict(truth="0110",package="PDIP-14"))[0]["key"]=="Xor@1"
        assert len(library(operation="preview",key="Xor@1"))>10
        assert library(operation="inspect",key="Divider@1")["report"]["versions"][1]["key"]=="Divider@2"
        assert library(operation="compare",key="Divider@1",other="Divider@2")["changed"]==["R1"]
        from_sheet=library(operation="review",format="drawing",info=dict(id="MyDrawing",title="My drawing"))
        assert set(from_sheet["manifest"]["model"]["ports"])=={"IN","OUT","GND"}
        assert len(from_sheet["manifest"]["model"]["devices"])==3
        preview=library(operation="place",key="Divider@1",target="NewX")
        assert preview["edits"][-1]["kind"]=="draw"
        assert tool("edit",projectId=pid,baseRevision=tool("inspect")["revision"],edits=preview["edits"],preview=True,requestId="library-preview")["ok"]
        imported=dict(format="spice",info=dict(id="ProbeCap",title="Low pass"),
                      document=".subckt stage IN OUT GND\nR1 IN OUT 1k\nC1 OUT GND 10u\n.ends stage")
        review=library(operation="review",**imported)
        assert not review["report"]["shareable"] and "original" not in review["manifest"]
        synced=rpc("tools/call",dict(name="library_lab",arguments=dict(request=dict(
            operation="save",digest=review["digest"],**imported))))
        assert json.loads(synced["content"][0]["text"])["ok"],synced
        assert library(operation="rebuild")["damaged"]==[]
        assert library(operation="inspect",key="ProbeCap@1")["manifest"]["model"]["devices"][1]["value"]==10
        print("LIBRARY_CLI_MCP_OK",flush=True)
        shelf_file=folder/"Library view.mrlab"
        shelf_log=folder/"library.log"
        assert command("create",file=shelf_file,title="Library lab")["ok"]
        trial=subprocess.run([*game,"--headless","--log-file",shelf_log,"--","--library-test",
                              "--test-project","--lab-file",shelf_file],timeout=45)
        report=shelf_log.read_text(encoding="utf-8",errors="replace")
        assert trial.returncode==0 and "LIBRARY_INPUT_OK" in report and "ERROR:" not in report,report[-1600:]
        saved=command("inspect",file=shelf_file)["circuit"]
        assert len(saved["library"])==3
        assert saved["drawing"]["symbols"]["X1"]["name"]=="Divider@1"
        assert saved["drawing"]["symbols"]["X2"]["name"]=="Divider@2"
        print("LIBRARY_REOPEN_OK",flush=True)
        start=tool("inspect")["revision"]
        carry=computer(operation="apply",projectId=pid,revision=start,requestId="cpu-output",commands=[
            dict(action="example",name="Carry"),dict(action="run"),dict(action="cursor",edge=11),dict(action="store",slot=1)])
        cap=carry["result"]["capture"]
        assert cap["cursor"]["bus"]["writeLed"] and cap["cursor"]["latch"]["selected"]==1
        assert cap["cursor"]["registers"]["leds"]==0 and cap["current"]["registers"]["leds"]==16
        assert cap["outputs"]==[dict(edge=12,pc=2,line=3,before=0,after=16)]
        assert computer(operation="compare")["result"]["matched"] is True
        assert computer(operation="fast")["result"]["registers"]["leds"]==16
        fault=computer(operation="preview",projectId=pid,revision=start+1,commands=[
            dict(action="wire",bit=4,enabled=False),dict(action="run")])
        assert fault["result"]["capture"]["comparison"]["mismatch"]=="A"
        keys=computer(operation="apply",projectId=pid,revision=start+1,requestId="cpu-keys",commands=[
            dict(action="example",name="Monitor"),dict(action="keys",text="WA>WB<P"),dict(action="run",count=256)])
        assert keys["result"]["capture"]["current"]["display"].startswith(">ABA")
        assert computer(revision=start+1)["result"]==carry["result"]
        print("COMPUTER_CLI_MCP_OK",cap["outputs"],flush=True)
        start=tool("inspect")["revision"]
        for name,keys,writes in [("Counter","",16),("Echo","ABA\n",6)]:
            source=computer(operation="examples",language="byte",example=name)["result"]["source"]
            check=computer(operation="check",source=source,keys=keys,profile="compact")["result"]
            assert check["matched"] and check["actual"]==check["expected"] and len(check["actual"]["transcript"])==writes
        built=computer(operation="apply",projectId=pid,revision=start,requestId="byte-build",commands=[
            dict(action="compile",source="out(15 + 1)"),dict(action="seek",line=1,column=8),dict(action="store",slot=2)])
        diagnostic=computer(operation="apply",projectId=pid,revision=start+1,requestId="byte-error",commands=[
            dict(action="compile",source="x=1\nout(300)")])
        assert diagnostic["result"]["page"]["error"]["line"]==2
        assert diagnostic["result"]["page"]["live"]==built["result"]["page"]["live"]
        assert computer(revision=start+1)["result"]==built["result"]
        print("BYTE_CLI_MCP_OK",flush=True)
        start=tool("inspect")["revision"]
        running=computer(operation="apply",projectId=pid,revision=start,requestId="os-boot",commands=[
            dict(action="boot",source="out(15+1)"),dict(action="launch",name="Monitor",text="WXPQ"),dict(action="launch",name="Echo",text="Z")])
        trace=running["result"]["capture"]["system"]
        assert trace["prompt"] and any(e["depth"]==2 and e["name"]=="Put" and e["a"]==90 for e in trace["events"])
        assert computer(operation="compare",count=4096)["result"]["matched"]
        fault=computer(operation="preview",projectId=pid,revision=start+1,commands=[dict(action="launch",name="Underflow")])
        assert fault["result"]["capture"]["stop"]=="STACK_UNDERFLOW"
        recovered=computer(operation="apply",projectId=pid,revision=start+1,requestId="os-back",commands=[dict(action="recover")])
        assert recovered["result"]==diagnostic["result"]
        assert computer(revision=start+1)["result"]==running["result"]
        print("OS_CLI_MCP_OK",flush=True)
        start=tool("inspect")["revision"]
        boot=firmware(operation="apply",projectId=pid,revision=start,requestId="fw-start",commands=[
            dict(action="example",name="Blink"),dict(action="build"),
            dict(action="break",address=0x2001000c),dict(action="run"),dict(action="step")])
        assert boot["revision"]==start+1
        events=boot["result"]["capture"]["events"]
        pin=next(e for e in events if e["signal"]=="GPIO19" and e["value"]==1)
        assert pin["ns"]==4000 and pin["source"]["line"]==6 and pin["pc"]==0x2001000c
        failed=firmware(operation="apply",projectId=pid,revision=start+1,requestId="fw-bad",commands=[
            dict(action="build",files=dict(main="nop\nnotAnOp x3")),dict(action="step")])["result"]
        assert failed["page"]["failed"]["error"]["at"]["line"]==2
        assert failed["page"]["activeHash"]==boot["result"]["page"]["activeHash"]
        assert failed["capture"]["current"]["tick"]==5
        raw=firmware(operation="review",projectId=pid)["result"]
        assert raw["verified"] is False and raw["declaredHash"]==failed["page"]["activeHash"]
        assert "notAnOp" in raw["lastSubmitted"]["main"] and "blink:" in raw["savedSource"]["main"]
        replay=firmware(revision=start+1)["result"]
        assert replay==boot["result"]
        print("FIRMWARE_CLI_MCP_OK",pin,flush=True)
        firmware_file=folder/"Firmware check.mrlab"
        firmware_log=folder/"firmware.log"
        assert command("create",file=firmware_file,title="Firmware lab")["ok"]
        fw_test=subprocess.run([*game,"--headless","--log-file",firmware_log,"--","--firmware-test",
                                "--test-project","--lab-file",firmware_file],timeout=50)
        fw_output=firmware_log.read_text(encoding="utf-8",errors="replace")
        assert fw_test.returncode==0 and "FIRMWARE_INPUT_OK" in fw_output and "ERROR:" not in fw_output,fw_output[-1800:]
        restored=command("inspect",file=firmware_file)["circuit"]["firmware"]
        assert restored["control"]["tick"]==129 and restored["failed"]["error"]["code"]=="ASM10"
        trace=json.loads(subprocess.check_output([*cli,"firmware",firmware_file,"{}"],text=True,timeout=20))["result"]
        assert trace["capture"]["current"]["serial"]=="A"
        assert trace["page"]["activeHash"]==restored["activeHash"]
        unverified=folder/"Unverified.mrlab"
        altered=json.loads(firmware_file.read_text(encoding="utf-8-sig"))
        altered["activeImage"]["hash"]="unverified"
        unverified.write_text(json.dumps(altered),encoding="utf-8")
        report=json.loads(subprocess.check_output([*cli,"firmware",unverified,'{"operation":"review"}'],text=True,timeout=20))
        assert report["result"]["declaredHash"]=="unverified" and report["result"]["verified"] is False
        assert command("inspect",file=unverified)["code"]=="FIRMWARE_IMAGE_MISMATCH"
        unverified.unlink()
        print("FIRMWARE_EXPORT_REOPEN_OK",flush=True)
        cpu_file=folder/"Saved CPU.mrlab"
        cpu_log=folder/"computer.log"
        assert command("create",file=cpu_file,title="Computer lab")["ok"]
        trial=subprocess.run([*game,"--headless","--log-file",cpu_log,"--","--computer-test",
                              "--test-project","--lab-file",cpu_file],timeout=60)
        report=cpu_log.read_text(encoding="utf-8",errors="replace")
        assert trial.returncode==0 and "COMPUTER_INPUT_OK" in report and "ERROR:" not in report,report[-1800:]
        machine=json.loads(subprocess.check_output([*cli,"computer",cpu_file,"{}"],text=True,timeout=20))["result"]
        assert machine["page"]["slots"][0]["run"]["board"]==machine["page"]["live"]["board"]
        assert machine["capture"]["cursor"]["edge"]==11 and machine["capture"]["outputs"]==cap["outputs"]
        assert machine["capture"]["comparison"]["checked"]==4
        print("COMPUTER_EXPORT_REOPEN_OK",flush=True)
        byte_file=folder/"Byte view.mrlab"
        byte_log=folder/"byte.log"
        assert command("create",file=byte_file,title="Byte lab")["ok"]
        byte_trial=subprocess.run([*game,"--headless","--log-file",byte_log,"--","--compiler-test",
                                   "--test-project","--lab-file",byte_file],timeout=45)
        byte_output=byte_log.read_text(encoding="utf-8",errors="replace")
        assert byte_trial.returncode==0 and "BYTE_INPUT_OK" in byte_output and "ERROR:" not in byte_output, byte_output[-850:]
        reopened=json.loads(subprocess.check_output([*cli,"computer",byte_file,"{}"],text=True,timeout=20))["result"]
        assert reopened["page"]["language"]=="byte" and reopened["page"]["source"]=="out(15 + 1)"
        assert reopened["page"]["live"]["board"]["compiled"]["map"][1]["at"]["column"]==8
        assert reopened["capture"]["cursor"]["edge"]==8 and reopened["capture"]["current"]["edge"]==16
        print("BYTE_EXPORT_REOPEN_OK",flush=True)
        os_file=folder/"OS view.mrlab"
        os_log=folder/"os.log"
        assert command("create",file=os_file,title="System lab")["ok"]
        os_trial=subprocess.run([*game,"--headless","--log-file",os_log,"--","--system-test",
                                 "--test-project","--lab-file",os_file],timeout=60)
        output=os_log.read_text(encoding="utf-8",errors="replace")
        assert os_trial.returncode==0 and "OS_INPUT_OK" in output and "ERROR:" not in output,output[-820:]
        resume=json.loads(subprocess.check_output([*cli,"computer",os_file,"{}"],text=True,timeout=20))["result"]
        assert resume["capture"]["system"]["program"]=="Landing" and resume["capture"]["current"]["registers"]["leds"]==4
        assert resume["page"]["suspended"]["live"]["edge"]==16
        print("OS_EXPORT_REOPEN_OK",flush=True)
        board_file=folder/"Board view.mrlab"
        board_log=folder/"board.log"
        assert command("create",file=board_file,title="Board lab")["ok"]
        pcb_trial=subprocess.run([*game,"--headless","--log-file",board_log,"--","--pcb-test",
                                  "--test-project","--lab-file",board_file],timeout=45)
        board_output=board_log.read_text(encoding="utf-8",errors="replace")
        assert pcb_trial.returncode==0 and "PCB_INPUT_OK" in board_output and "ERROR:" not in board_output,board_output[-1500:]
        snapshot=command("inspect",file=board_file)
        assert snapshot["views"]["second"]["turns"]==2 and snapshot["views"]["second"]["back"]
        assert snapshot["circuit"]["layout"]["route"]=="Compact"
        assert snapshot["circuit"]["layout"]["footprint"]=="PW"
        print("PCB_REOPEN_OK",flush=True)
        histories=[]
        for cadence in (30,120):
            logic_file=folder/f"Logic {cadence}.mrlab"
            logic_log=folder/f"logic-{cadence}.log"
            assert command("create", file=logic_file, title="Logic lab")["ok"]
            trial=subprocess.run([*game,"--headless","--fixed-fps",str(cadence),"--log-file",logic_log,
                                  "--","--logic-test","--test-project","--lab-file",logic_file],timeout=45)
            report=logic_log.read_text(encoding="utf-8",errors="replace")
            assert trial.returncode==0 and "LOGIC_INPUT_OK" in report and "ERROR:" not in report,report[-1800:]
            histories.append(json.loads(report.split("LOGIC_HISTORY ",1)[1].splitlines()[0]))
            restored=command("inspect",file=logic_file)
            assert restored["circuit"]["digital"]["module"]=="Parity"
            assert restored["circuit"]["digital"]["vectors"][-1]["expect"]=="1"
        assert histories[0]==histories[1] and len(histories[0])>50
        print("LOGIC_CADENCE_OK",len(histories[0]),"events at 30 and 120 FPS",flush=True)
    finally:
        mcp.stdin.close()
        for child in [mcp, app]:
            if child.poll() is None:
                try:
                    child.wait(timeout=3)
                except subprocess.TimeoutExpired:
                    child.kill()
                    child.wait()
        if log.exists():
            print(log.read_text(encoding="utf-8", errors="replace"))
