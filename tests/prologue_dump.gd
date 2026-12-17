extends SceneTree
## Снимок данных вступления для сверки с C# (unity/Kvartal.Story.Tests/PrologueFlowTests.cs):
## реплики из lines.gd, имена тактов и переходы между ними, прочитанные из prologue.gd.
## godot --headless --path . --script tests/prologue_dump.gd -- --out=tests/golden/prologue_lines.json
const Lines := preload("res://scripts/arrival/lines.gd")

func _initialize() -> void:
	var out_path := "tests/golden/prologue_lines.json"
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--out="):
			out_path = arg.substr(6)
	var cues := {}
	for beat in Lines.CUES:
		cues[beat] = Lines.CUES[beat]
	var src := FileAccess.get_file_as_string("res://scripts/arrival/prologue.gd")
	var lines := src.split("\n")
	var beats: Array = []
	var enum_re := RegEx.create_from_string("enum Beat \\{([^}]*)\\}")
	var found := enum_re.search(src)
	if found:
		for name in found.get_string(1).split(","):
			beats.append(name.strip_edges())
	var transitions: Array = []
	var branch := ""
	var pending := ""
	var in_frame := false
	var in_advance := false
	var branch_re := RegEx.create_from_string("^\\t\\tBeat\\.([A-Z]+)(?:,Beat\\.([A-Z]+))?:(.*)$")
	var at_re := RegEx.create_from_string("if t>=([0-9.]+):")
	var to_re := RegEx.create_from_string("_beat\\(Beat\\.([A-Z]+)\\)")
	var drive_len := ""
	var len_re := RegEx.create_from_string("var u := clampf\\(t/([0-9.]+),0,1\\)")
	for line in lines:
		if line.begins_with("func _frame"):
			in_frame = true
			in_advance = false
		elif line.begins_with("func advance"):
			in_advance = true
			in_frame = false
		elif line.begins_with("func "):
			in_frame = false
			in_advance = false
		if not (in_frame or in_advance):
			continue
		var lm := len_re.search(line)
		if lm:
			drive_len = lm.get_string(1)
		var bm := branch_re.search(line)
		if bm:
			# «Beat.RADIO,Beat.LIVE:» делят ветку; переход в ней принадлежит второму такту.
			branch = bm.get_string(2) if bm.get_string(2) != "" else bm.get_string(1)
			pending = ""
			var rest := bm.get_string(3)
			var to := to_re.search(rest)
			if to and in_advance:
				transitions.append({"kind": "manual", "from": branch, "to": to.get_string(1), "at": ""})
			continue
		if in_frame and branch.is_empty():
			continue
		var am := at_re.search(line)
		var tm := to_re.search(line)
		if am:
			pending = am.get_string(1)
		if "if u>=1" in line and tm:
			transitions.append({"kind": "auto", "from": branch, "to": tm.get_string(1), "at": "u1"})
			continue
		if tm and pending != "":
			transitions.append({"kind": "auto" if in_frame else "manual", "from": branch, "to": tm.get_string(1), "at": pending})
			pending = ""
	var file := FileAccess.open(out_path, FileAccess.WRITE)
	file.store_string(JSON.stringify({"cues": cues, "beats": beats, "transitions": transitions, "drive_seconds": drive_len}, "\t"))
	file.close()
	print("[prologue_dump] wrote ", out_path, " beats=", beats.size(), " transitions=", transitions.size())
	quit()
