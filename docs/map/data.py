# -*- coding: utf-8 -*-
"""Project map data for Kvartal 01 · Atlas.

Edit manually or use an agent following docs/map/UPDATE.md. Then run python3 docs/map/build.py.
Node statuses
  done   — verified at the required level (Unity work ran and was accepted)
  next   — requires owner action
  wip    — interim result, stage still open
  after  — merged into main, awaiting Unity checks
  future — not started
"""

REPO = "https://github.com/rullina/kvartal01"
def pr(*nums):
    return [[f"PR #{n}", f"{REPO}/pull/{n}"] for n in nums]

def issues(*nums):
    return [[f"Issue #{n}", f"{REPO}/issues/{n}"] for n in nums]

M4_LOG = f"{REPO}/issues/203#issuecomment-7912926788"
I13_HANDOFF = f"{REPO}/blob/31ec2d2969a083f62925409b38ce8f57a78547c9/docs/unity/i13-pashok.md"

# Record the latest journal entry reviewed for ongoing work.
def journal(comment):
    return f"{REPO}/issues/203#issuecomment-{comment}"

def report(name):
    return I13_HANDOFF.replace("i13-pashok.md", f"i13-p7-{name}.md")

# Show the player experience first. Expand for measurements and links.
VIEW_LOG = ["View check", journal(7929125707)]
HUD_LOG = ["Prompt font", journal(7929124752)]
REVIEW = ["Review of five workstreams", journal(7929919646)]
WIN_LOG = ["Windows build", journal(7930747669)]
DUO = [["Handoff", journal(7935895583)], ["Checks", journal(7949772839)],
       ["Replay input", journal(7949919928)], ["Free driving", journal(7950042741)],
       ["Launch sequence", f"{REPO}/blob/95bd95bb2068a788066a3f4334b18e65b6e5ed46/docs/unity/duo-sol.md"]]
DUO_WIN = [["Windows input and hits", journal(7957333881)],
           ["Shoulder and chest boundary and remaining checks", journal(7957400746)]]
DUO_YARD = ["Test turn and return on foot", journal(7934191881)]
CAMERAS = ["Reshoot report", f"{REPO}/blob/b905cff239c5bb7069be26e3437e28088f50b695/docs/unity/i13-jarvis-handoff.md"]
MARKS = ["Marks after a push", f"{REPO}/blob/c71099b798033ab7e339e7c91ba4c38367cf5894/docs/unity/character-reaction.md"]
decision = dict(
    title="Choosing character physics",
    date="22 December 2026",
    asofDate="2026-12-22",
    context="We replay the same scenes on two test rigs. Which fighter takes a hit, falls and tries to stand more naturally?",
    sources=[["Comparison criteria", journal(7890238985)], ["Team report", I13_HANDOFF]],
    candidates=[
        dict(title="ARSA Standalone",
             result="The fighter’s shoulder now stays outside the car in a head-on impact.",
             check="In a side impact the hand still passes through metal. Check how the fighter slides along the ground.",
             detail="We fixed arm movement. At 80 km/h the shoulder used to sink almost 3 cm into the bodywork. On replay it stayed outside, but the hand still penetrated the metal by 2 mm in a turn.",
             measure="Test rig 4b5e560, pose mode. Peak D2 point penetration in the straight run fell from 2.901 to 0 cm. At −10° the hand model itself still penetrated 2.24 mm. These measurements differ.",
             sources=issues(231)+[["Measurements", report("arsa")]]),
        dict(title="Open Delirium++",
             result="The right foot now stays outside the car in a head-on impact.",
             check="At an angle the leg still passes through the bodywork. Check how far the impact throws the fighter.",
             detail="The engine now detects foot contact with the bumper earlier. Other body parts still pass through the car. The same impact now throws the fighter almost a meter farther.",
             measure="Test rig 4b5e560, sweep mode. Peak D2 penetration in the straight run fell from 17.637 to 4.978 cm. Across all runs, 6 rows still showed end-of-step penetration up to 17.8815 cm.",
             sources=issues(232)+[["Measurements", report("open")]]),
    ],
    caveat="Neither engine got the fighter back on his feet within four seconds of an 80 km/h impact.",
    marks=MARKS,
    audit=["Measurement review", journal(7911986120)],
    lab=dict(
        status="Choice pending · the owner decides on their PC",
        shared="After a hard impact the fighter stays down in both engines. Compare the replays on your PC.",
        checked="Results matched with and without recording. Windows tests confirmed controls and hits on both fighters, but each "
                "engine failed twice near hit boundaries.",
        scale=18, scenes=12,
        metrics=[
            dict(style="Gentle pose correction", short="ARSA · softer", before=2.901, after=0, inside=0),
            dict(style="Sharp impact response", short="Open++ · sharper", before=17.637, after=4.978, inside=6),
        ],
        detail="All 84 checks matched with and without recording, including vehicle impacts, strikes, engine switches and views from "
               "both sides. Both engines showed sliding in 10/12 scenes. At 80 km/h, 0/2 recovered within 4 s. Straight-run depth "
               "and end-of-step overlaps were measured separately. A separate two-fighter Windows run is still testing recovery "
               "after a nonfatal hit, routes, audio and smoothness.",
        sources=pr(283,291)+[REVIEW, WIN_LOG]+issues(284)+DUO+DUO_WIN,
    ),
    trials=[
        dict(id="pistol", title="Pistol shot", tab="Shot", sub="Body response and marks",
             badge="Input verified", result="Windows tests confirmed hits on both fighters and the end face, the strike, reset and "
                                             "blocked fire while paused. Hits still fail in some areas.",
             detail="Win64 09a8850, two fighters. ARSA returned miss twice at the edge of the head after B. Open++ returned mismatch "
                    "17→10 twice at the shoulder and chest boundary. On separate rig #269 under Wine/X11, turning and firing worked "
                    "immediately after reset. In #126, body and floor marks appeared in 21/21 trials and cleared on reset.",
             sources=issues(269)+pr(126)+[MARKS, ["Controls check", journal(7912870082)], ["Shooting", report("pm")]]+DUO_WIN),
        dict(id="duel", title="Physics duel", tab="Duel", sub="Block, breakthrough and dodge",
             badge="Block and dodge work", result="The first punch hit the glove. The second broke through the guard. In another trial a sidestep avoided the punch.",
             detail="#234 · two exchanges in the same scenario.", sources=[["Duel analysis", report("duel")]]+issues(234)),
        dict(id="niva", title="Niva impact", tab="Niva impact", sub="Impact visible from both sides",
             badge="View fixed", result="The cameras moved to the street. The building no longer blocks the impact. Compare contact and the fall from both sides.",
             detail="#279 · camera X −15.37/−10.865 → −7.25/−5.125 m. Originally 2,650/3,760 flags and 14 gaps. On 18677ba, 0/3,760 "
                    "views obstructed. #274 · ARSA showed a 4.65 mm gap on the right at 30 km/h.",
             sources=[CAMERAS, VIEW_LOG, ["Fighter position", journal(7922531817)]]+issues(279,274)),
        dict(id="fall", title="Fall and recovery", tab="Fall and recovery", sub="Still down after impact",
             badge="Recovery under review", result="After a hard impact, the fighter slides along the road and stays down in both "
                                                "engines. Recovery after a nonfatal hit is a separate test.",
             detail="Sliding in 10/12 scenes per engine. At 80 km/h, 0/2 recovered within 4 s in either engine. The regular scene’s "
                    "recovery jerk was fixed. Two-fighter recovery after a nonfatal hit is still under test on Win64 09a8850.",
             sources=pr(164,283)+[REVIEW, DUO_WIN[1]]),
    ],
    decision="Check controls, audio and smoothness on Windows. Compare the replays and choose an engine.",
    tasks=[
        dict(title="Replays and vehicle impacts", owner="Пашок", status="Результат передан", job="work-i13-zvezda", comment=7929919646,
             result="Reviewed all five workstreams. PR #283 merged the results into main at b8915cb. All 84 checks matched with and without recording.",
             next="Compare both systems live on Windows.", sources=[REVIEW, CAMERAS]+pr(283)+issues(235)),
        dict(title="Does the building hide the car?", owner="Босс", status="Получено", job="issue-279", comment=7929125707,
             result="Пашок confirmed the building no longer hides the impact on 18677ba. Obstructed frames 0/3,760.",
             next="Compare both sides during free driving.", sources=[VIEW_LOG]+issues(279)),
        dict(title="In-car text", node="c-hud", owner="Босс", status="Получено", job="issue-278", comment=7929124752,
             result="Empty HUD rectangles stem from the font. LegacyRuntime has 1,548 lines and 56 missing FontAsset references. KvartalPauseFont includes all 66/66 Russian letters but lacks U+00B7.",
             next="The font fix and Win64 rerun were deferred to the next build.", sources=issues(278)+[HUD_LOG]),
        dict(title="Two courtyard fighters", node="a-reaction", owner="Компек", status="Ждёт проверки", job="work-i13-duo", comment=7957400746,
             result="Win64 09a8850 confirmed input, hits on both fighters and the end face, F to strike, B to reset and disabled "
                    "left click on pause. After B, ARSA reported miss twice at the head edge. Open++ reported mismatch 17→10 twice "
                    "at the shoulder and chest boundary. In a separate courtyard trial (#288), stock PhysX passed entry, one reverse "
                    "turn, exit and return on foot. Preliminary radius 4.37 m.",
             next="Finish testing recovery after a nonfatal hit, routes, audio and frame rate. The standard Windows build has a "
                  "separate check from the courtyard trial. Reproducing the original demos is future work. The owner chooses the "
                  "engine after testing on Windows.",
             sources=pr(291,293)+DUO+DUO_WIN+issues(288)+[DUO_YARD]),
        dict(title="Windows check", node="i13-report", owner="Пашок", status="Ждёт проверки", job="work-i13-win64-test", comment=7930747669,
             result="Delivered Kvartal-I13-Win64-Ready.zip at 3a8bb8e. SHA-256 8fb8e0c81f318ef2e4268c2b20e15912dd23dfa806fb79c328ecb778ce76112b. Launch and Tab verified under Wine.",
             next="Run START-I13.cmd on Windows, assess sound, controls and FPS, then choose an engine.", sources=issues(284)+[WIN_LOG]),
        dict(title="Impact from the right", owner="Босс", status="Получено", job="issue-274", comment=7922434301,
             result="With identical car motion, first contact occurred at different times. Джарвис confirmed the feet were positioned differently.",
             next="Check pose changes before impact.",
             sources=[["Analysis", journal(7922388640)], ["Receipt", journal(7922434301)], ["Measurement", journal(7922531817)]]),
    ],
    # Title, overview caption, icon, reader details and reference nodes.
    topics=[
        ("Courtyard and school", "From the entrance to the classroom", "school", [
            ("Classroom 203", "This is where the district began. Moving desks and chairs opened a path past the cabinets. The owner has walked from the corridor into the room.", ["room","c-door"]),
            ("Across the courtyard", "Enter the building, come back out, get into the Niva and drive away. Two automated runs passed. A manual run remains.", ["hz-m1","hz-m4"]),
            ("People and objects", "Three adults stand inside. You can walk between them and push a crate. Check how they react when you get close.", ["hz-m2","props-115"])]),
        ("Behind the wheel", "Bodywork, glass and road", "car", [
            ("Side impact", "Light and heavy impacts leave different dents. Existing damage survives another collision. Two stages of glass damage were tested.", ["hz-m3","t-dmg"]),
            ("Driver’s view", "Camera position and vehicle stability changed after the first drive. Try again on PC to judge steering comfort and road visibility.", ["bugs-196","t-key"]),
            ("Back on the road", "Restarting restores the bodywork and glass. Watch for stutters at the instant of impact on the next drive.", ["hz-m4","w11-frame"])]),
        ("Movement and audio", "Footsteps, camera and pause", "sound", [
            ("Underfoot", "On a separate test ground, three surfaces already sound distinct. Footsteps fade when you stop. The sounds are temporary.", ["steps-140"]),
            ("Back in the game", "Switching windows used to jolt the camera. The owner verified the fix on their PC. The view now stays put.", ["camera-215"]),
            ("Continue where you left off", "On the test ground, both position and view direction survived restart. Courtyard and engine sounds still need a joint listening test.", ["checkpoint-141","demo-e"])]),
        ("Destruction", "Windows, furniture and fire", "wall", [
            ("Window and crate", "A separate test ground passed three checks of the window, props and reset. You can already push the crate in the shared scene.", ["props-115"]),
            ("Walls and debris", "Rules for staged wall destruction are ready. We still need to see how fragments scatter in the game.", ["d-key","p-key"]),
            ("Fire", "The team calculated how fire spreads and smoke accumulates. Fire visuals remain untested in the game.", ["d-fire","d-fx"])]),
        ("World and characters", "District, light and Yarik", "building", [
            ("Beyond the courtyard", "Building positions and shapes are ready for the district. How the streets look at eye level remains open.", ["w-dist","tavda-atlas"]),
            ("Time of day", "We have seen the courtyard in daylight. The day-to-evening transition is calculated. Changes in light and shadows on the buildings remain unseen.", ["l-rp","l-sky"]),
            ("Yarik and the opening", "Yarik is intended to lead the squad. Dialogue remains a draft. You can roam the courtyard freely without following a story sequence.", ["st-key","st-yar","st-ep"])]),
    ],
    history=[
        ("First route", "Courtyard, school and Niva", "We started with one room and a doorway. Now you can cross the building and drive out of the courtyard. Two trials passed. The owner still needs to try the full route on their PC.", [["Route", M4_LOG]]+pr(265,217)),
        ("Early trials", "Why the fighter falls", "Initially, impact strength determined falls. Balance helped the fighter hold the rifle while getting up, but the game still set the fall timing. Further work on this trial is unconfirmed.", pr(220,227)),
        ("Shortlist", "From 23 options to two", "The review covered 23 options. Active Ragdoll Creator was awaiting its package. The original Delirium required GTA IV. Open Delirium++ runs independently and is now being compared with ARSA.", issues(213,218)+[["Comparison pair",journal(7890238985)]]),
        ("Separate trial", "Aim and balance", "PuppetMaster and Final IK put the barrel on target. Independent loss of balance and attempts to brace with a hand remain unverified. Trial deferred.", pr(228)),
        ("Separate trial", "First-person duel", "The owner tried an early duel. Today’s comparison uses another fight where both systems take identical hits. Continuing the early duel is unconfirmed.", issues(219)+pr(221)+[["New duel",report("duel")]]),
        ("Now", "Replays from both sides", "A building blocked the view in the first video. The team moved the cameras closer to the road and recorded again. The impact is now visible.", [VIEW_LOG,CAMERAS,["Cameras",journal(7922531817)]]),
    ],
)

statuses = {
 "done":   {"label": "Done", "color": "#65e3b2", "hint": "verified at the required level, filled with a check mark"},
 "next":   {"label": "Next step", "color": "#ffb44a", "hint": "requires the owner, amber outline and arrow"},
 "wip":    {"label": "In progress", "color": "#56cdfa", "hint": "interim result available, acceptance or status unclear"},
 "after":  {"label": "Merged", "color": "#b5a3f4", "hint": "in main, awaiting Unity verification"},
 "future": {"label": "Planned", "color": "#7d8bab", "hint": "not started, dotted outline"},
 "locked": {"label": "Locked", "color": "#566079", "hint": "dimmed with a lock"},
 "fork":   {"label": "Option", "color": "#c7cde0", "hint": "double outline, “or”"},
}

families = [
 {"id": "src",  "name": "Original", "x": -1100, "y": 15, "tint": "#65e3b2"},
 {"id": "gem",  "name": "Analysis", "x": -602, "y": -158, "tint": "#65e3b2"},
 {"id": "k203", "name": "Classroom 203", "x": -10, "y": -5, "tint": "#ffb44a"},
 {"id": "rub",  "name": "First milestone", "short": "Milestone", "x": 575, "y": 170, "tint": "#8aa0d0"},
 {"id": "world","name": "World", "x": -1350, "y": -473, "tint": "#8a7fc0", "rail": False},
 {"id": "light","name": "Lighting and shaders", "short": "Light", "x": -886, "y": -754, "tint": "#7f8fb8", "rail": False},
 {"id": "fnd",  "name": "Project and CI", "x": -217, "y": -625, "tint": "#5f8fa8", "rail": False},
 {"id": "core", "name": "Player and core", "short": "Player", "x": 328, "y": -794, "tint": "#7d78b8", "rail": False},
 {"id": "wpn",  "name": "Weapons", "x": 880, "y": -446, "tint": "#6f86c0", "rail": False},
 {"id": "act",  "name": "People and AI", "x": 1660, "y": -731, "tint": "#7d78b8", "rail": False},
 {"id": "snd",  "name": "Audio", "x": -630, "y": 683, "tint": "#5f8fa8", "rail": False},
 {"id": "dest", "name": "School destruction and fire", "short": "Destruction", "x": -215, "y": 492, "tint": "#6a80b0", "rail": False},
 {"id": "phys", "name": "PhysX and cloth", "short": "Physics", "x": 432, "y": 760, "tint": "#6a80b0", "rail": False},
 {"id": "tech", "name": "Vehicles", "x": 1145, "y": 644, "tint": "#5f8fa8"},
 {"id": "story","name": "Story and Yarik", "short": "Story", "x": 1850, "y": 332, "tint": "#8a7fc0"},
 {"id": "demo", "name": "Courtyard demo", "short": "F1 demo", "x": 1370, "y": -158, "tint": "#56cdfa"},
 {"id": "hz",   "name": "Horizon", "x": 2130, "y": -158, "tint": "#ffb44a"},
]

N = []
def node(**k):
    N.append(k)

# ---------- Original and analysis (as in v8) ----------
node(id="godot", fam="src", t="Godot game", sub="original project · 12 tracks", st="done", ico="building", size="key",
     why="Kvartal 01 in Godot 4.6 (Forward+, Jolt physics), build 32 (tag build-32). This working version remains the reference for Unity comparisons.",
     steps=["12 tracks covering people, animation, bodies, vehicles, school, lighting, map, Yarik, story, audio, weapons and core", "CI builds for Windows"])
node(id="gemini", fam="gem", t="Gemini analysis", sub="three documents received", st="done", ico="folder", size="key", **{"from": ["godot"]},
     why="Gemini analyzed the original game and delivered three documents. These are historical references. The current goal is to port the design and finished assets. Parity is optional.")
node(id="doc-route", fam="gem", t="Game route", st="done", ico="route", **{"from": ["gemini"]}, a=-144, r=188, why="How the player progresses, scene by scene.")
node(id="doc-sys", fam="gem", t="System map", st="done", ico="systems", **{"from": ["gemini"]}, a=-103, r=168, why="Which systems make up the game and how they connect.")
node(id="doc-check", fam="gem", t="Migration checklist", st="done", ico="check", **{"from": ["gemini"]}, a=-52, r=202, why="What to port to Unity and in which order.")

# ---------- Classroom 203 ----------
node(id="room", fam="k203", t="Classroom 203 in Unity", sub="main node", st="done", ico="door", size="main", **{"from": ["gemini"]},
     why="The first migration test rebuilt one game room in Unity. It passed on 17 December with a Win64 build, automated tests on RTX 3060 and manual acceptance by the owner.",
     crit=[["room visible", 1, "c-see"], ["doorway passable", 1, "c-door"]],
     ok="Unity 6000.3.30f1 imported 683 renderers. Win64 Mono built and PhysX tests TS-01…05 ran on RTX 3060 with 0 errors. Two Godot cameras matched within 0.106 pixels. The owner accepted the standalone classroom and corridor build. PR #6 is in main.",
     no="FPS, audio and seating characters at desks (no characters yet). Lighting differs from Godot as documented in the report.",
     pr=pr(6))
node(id="c-see", fam="k203", t="Room visible", st="done", ico="eye", **{"from": ["room"]}, a=-125, r=185, why="First classroom 203 criterion.")
node(id="c-door", fam="k203", t="Through the door", st="done", ico="door", **{"from": ["room"]}, a=-55, r=185, why="The second criterion is walking through the classroom door (TS-04). Moving desks and chairs in Unity widened the path by the cabinets from 0.72 to 1.44 m.")
node(id="c-pc", fam="k203", t="PC build", sub="owner’s PC selected and verified", st="done", ico="pc", **{"from": ["room"]}, a=-110, r=189,
     why="Unity could not run in the cloud (about 9 GB for the editor alone), so Codex imported and built in one session on the owner’s PC. The cloud option was unnecessary.",
     ok="Import, Win64 Mono, texture name fixes and text occlusion fixes.", no="Unity in the cloud remained untested.")

# ---------- First milestone ----------
node(id="rubezh", fam="rub", t="Menu → Niva → yard → 203", sub="RT-01…12 passed on Windows", st="done", ico="car", size="key", **{"from": ["room"]},
     why="The first connected route ran in a separate Unity pilot. The route, menu and approach to 103 fixes and curtain shadow fix merged into main.",
     steps=["Menu", "Niva", "Courtyard", "Classroom 203"],
     ok="Report #83 says base 39dafdf passed RT-01…12 on Windows with 13 frames and zero errors in both reports. A separate A/B test verified the curtain shadow fix.",
     no="Repeat the standard run on the curtain fix commit from #83. FPS, headphone audio and the route in the shared Unity project remain untested.",
     pr=pr(9, 82, 83))
node(id="r-menu", fam="rub", t="Menu", st="done", ico="menu", **{"from": ["rubezh"]}, a=-139, r=235, why="Pilot verified menus, New Game, pause and continuing from a file.")
node(id="r-niva", fam="rub", t="Niva", st="done", ico="car", **{"from": ["r-menu"]}, a=-116, r=284, why="Pilot verified the drive, skip, parking, trunk and exit.")
node(id="r-yard", fam="rub", t="Courtyard", st="done", ico="yard", **{"from": ["r-niva"]}, a=-78, r=209, why="Pilot verified the approach to Block A and loading the courtyard checkpoint.")
node(id="r-203", fam="rub", t="Classroom 203", st="done", ico="door", **{"from": ["r-yard"]}, a=-40, r=253, why="Pilot verified the direct route to 203 and the detour through 103.")
node(id="r-first", fam="rub", t="First shared launch", sub="Unity 6000.3.30f1 · Windows", st="done", ico="pc",
     **{"from": ["rubezh"]}, a=30, r=248,
     why="FirstRun checks the environment, URP, import and build. See М4 for CourtyardNiva gameplay checks.",
     ok="The owner accepted clean launch, URP, the D1 test rig and mouse input on Windows. First launch guides were updated.",
     pr=issues(195)+pr(199, 243, 248, 250))

# ---------- Project and CI ----------
node(id="f-proj", fam="fnd", t="Shared Unity project", sub="Unity 6000.3.30f1 · URP", st="done", ico="cube", size="key", **{"from": ["doc-check"]},
     why="Main project unity/Kvartal01. FirstRun checks the environment. The game build opens CourtyardNiva.",
     ok="GameCI passes import, EditMode and Win64. The owner tested a clean URP project and launched CourtyardNiva on Windows.",
     pr=pr(52, 181, 199, 250)+issues(195))
node(id="f-contracts", fam="fnd", t="Contracts and stubs", sub="U-00a/b", st="done", ico="gear", **{"from": ["f-proj"]},
     a=-172, r=206, why="Shared interfaces for damage, objectives and surfaces, an event bus and Godot→Unity layer mapping. UnityEngine stubs let CI compile adapters without the editor.",
     ok="Merged 17 December. Contracts passed 25 tests, AdapterCheck 21 and all other dotnet suites passed. Ballistics and Weapons switched to contracts.",
     no="Unity did not run. Stubs were written from memory of the Unity 6 API without verifying it. Core/State and AI switched to contracts (#69). Other ports remain.",
     pr=pr(37, 69))
node(id="f-ci", fam="fnd", t="Unity-CI", sub="U-91 · EditMode and Win64", st="done", ico="check", **{"from": ["f-proj"]},
     a=-115, r=211, why="GitHub Actions workflow for import, EditMode tests and Win64 builds.",
     ok="GameCI imports the project and builds Win64. The full #265 run passed for both Unity projects.",
     pr=pr(35, 265)+[["Unity CI run", f"{REPO}/actions/runs/50799150874"]])
node(id="f-lic", fam="fnd", t="Unity CI run", sub="import and build verified", st="done", ico="gear", **{"from": ["f-ci"]},
     a=-96, r=300, why="At d2ea8dc, 99 EditMode tests passed and Win64 built. М4 passed 30 of 30 checkpoints under Wine.",
     pr=pr(217, 225))
node(id="f-status", fam="fnd", t="Status table", sub="U-90", st="done", ico="systems", **{"from": ["f-proj"]},
     a=-64, r=221, why="docs/unity/status.md tracks task → Godot → Unity → verification. After accepting the Gemini packages, #99 synchronized the board and summary.",
     ok="JSON, summary generator and 52 cards verified in Chromium.", no="Each scan refreshes the PR snapshot.", pr=pr(45, 49, 99))
node(id="f-parity", fam="fnd", t="Parity test rig", sub="U-03", st="after", ico="eye", **{"from": ["f-proj"]},
     a=-16, r=247, why="Capture points and Godot vs Unity tests compare the same frames and values on both sides.",
     ok="Godot 4.6.2 exports 17 points and 9 setup records. Two runs matched byte for byte. Six runner tests passed on C# stubs.",
     no="Unity runner, real paired frames, Windows and FPS.", pr=pr(16, 81))

# ---------- World ----------
node(id="w-exp", fam="world", t="Godot world export", sub="U-01 · district and school", st="done", ico="building", size="key", **{"from": ["godot"]},
     why="Export the Godot district and school as meshes, materials, lights, collisions and markers for Unity. See docs/unity/export-format.md.",
     ok="Two consecutive headless Godot 4.6.2 exports matched byte for byte. 168 meshes, 115 thousand triangles, 536 bodies, 49 lights, 93 markers, about 17 MB.",
     no="Unity, Windows and GPU untested.", pr=pr(15))
node(id="w-imp", fam="world", t="World importer", sub="U-01b", st="after", ico="folder", **{"from": ["w-exp"]},
     a=-141, r=252, why="Build the full school and district in Unity from exported meshes, materials, lights, colliders and markers.",
     ok="Read 169 meshes and mapped 30 of 30 shader materials on a fresh export.",
     no="FullExportTests expects 168 meshes and also fails on the original main. Check the full import and materials in Unity URP on PC.", pr=pr(39, 92))
node(id="w-dist", fam="world", t="District geometry and data", sub="U-20", st="after", ico="yard", **{"from": ["w-exp"]},
     a=172, r=190, why="C# reproduces 132 buildings, colors, district RNG order (seed 5245) and geometry for Unity.",
     ok="Data passed Godot --check and 20 of 20 dotnet tests. C# geometry passed 44 tests. Six stages matched Godot on instances, collisions, cover, lamps and rnd() state.", no="School and Block B, fences, building geometry, poles and wires, cars and roofs await porting. Unity untested.", pr=pr(38, 70))
node(id="w-assets", fam="world", t="Asset pipeline", sub="U-02", st="after", ico="gear", **{"from": ["w-exp"]},
     a=-72, r=183, why="Convert models, textures and clips for Unity and check Rocketbox skeletons.",
     ok="Python scripts and headless Godot, test_pipeline.py failures=0.", no="C# compilation, Unity, glTFast and clip X axis unverified.", pr=pr(18))
node(id="w-env", fam="world", t="Environment models", sub="Gemini 3 · steps 1–13", st="after", ico="building", **{"from": ["w-assets"]},
     a=-40, r=234, why="Merged 39 complexes, 41 OBJ models and a URP prefab builder for the school, courtyards, housing and stadium.",
     ok="Verified 160 SHA-256 hashes, 41 model sets, 118 collision boxes and a Blender contact sheet.",
     no="Models still need placement in working scenes. Build prefabs on PC and check scale, materials, collisions, lighting and FPS.", pr=pr(97))
node(id="w-school", fam="world", t="School interior and furniture", sub="U-22 · CourtyardNiva slice", st="wip", ico="school", **{"from": ["w-imp", "w-env"]},
     a=-110, r=258, why="The walkable sandbox interior includes a short corridor, classroom 203 and furniture.",
     ok="The shared М4 run verified entry and exit. Classroom and corridor lights are separate.",
     no="Inspect visuals and paths manually. Full building geometry import is a separate task.", pr=pr(94, 97, 166, 169))

# ---------- Lighting and shaders ----------
node(id="l-sky", fam="light", t="Day cycle and sky", sub="U-21", st="after", ico="sun", size="key", **{"from": ["w-exp"]},
     why="Godot sky, lighting and day-to-evening calculations ported to C#.",
     ok="2,487 dotnet checks matched Godot at 12 times of day within 2e-5. A corrupted table fails the test.",
     no="Unity, sky rendering, tone mapping, rays and frames at k=0, 0.11, 0.68, 1.", pr=pr(30))
node(id="l-shade", fam="light", t="URP shaders", sub="U-22a", st="after", ico="layers", **{"from": ["l-sky"]},
     a=-157, r=172, why="The importer maps all 15 original Godot shaders. Lit materials now support DepthNormals for SSAO.",
     ok="Linux verified 15 of 15 shaders and compiled 107 HLSL stages with a URP stub. Checks ran again after screen effect changes.",
     no="Unity 6 import with URP, Forward+, SSAO, Opaque Texture, visual parity and FPS.", pr=pr(68, 92, 95))
node(id="l-rp", fam="light", t="URP by default", sub="URP 17.3 · Windows verified", st="done", ico="eye", **{"from": ["l-sky"]},
     a=-31, r=203, why="URP is the default in the main Unity project. The I-02 / I-04 courtyard daylight and materials pilot merged into main.",
     ok="Verified four Win64 pilot frames and a clean project launch on Windows.",
     no="Shared scene visuals and performance comparisons on the owner’s PC remain open.",
     pr=pr(52, 129, 199)+issues(121, 195))
node(id="l-beam", fam="light", t="Light rays", st="after", ico="lamp", **{"from": ["l-shade"]},
     a=-107, r=226, why="Ported the ray shader and mapped its parameters in the importer.",
     ok="Included in static checks of the URP shader package.", no="In-game ray appearance, frames and FPS in Unity.", pr=pr(68, 92))

# ---------- Player and core ----------
node(id="c-player", fam="core", t="Player and camera", sub="U-11 · movement and view", st="wip", ico="person", size="key", **{"from": ["f-proj"]},
     why="Player movement, stances, camera height, auto-step, ladder and view follow docs/fps-rules.md. Includes the player adapter.",
     ok="Compared 697 initial ticks and 1,933 auto-step, ladder and view frames with Godot 4.6.2. Passed 33 C# tests and 27 adapter tests on stubs.",
     no="Full movement and view assessment on the target SHA. The owner separately verified camera jerk fix I-05 in Win64.",
     pr=pr(48, 71, 169, 216)+issues(215))
node(id="c-state", fam="core", t="Settings, chapters, menus", sub="U-10 · I-24", st="wip", ico="menu", **{"from": ["c-player"]},
     why="Ported settings, saves, objectives, route, chapters and menus. The FPS audit added a crosshair toggle, palette and automatic quality threshold in Godot.",
     ok="Core passed 84 .NET tests. The combined audit tree passed 51 Godot regression scenarios.",
     no="Shared scene pause and settings merged in #170. Check behavior manually on Windows.",
     pr=pr(22, 95, 141, 170))
node(id="c-input", fam="core", t="Input and pause adapter", sub="U-10 · shared Win64", st="wip", ico="gear", **{"from": ["c-state"]},
     why="Input System keys work on the Russian layout. Held actions follow bindings and pause preserves slow motion.",
     ok="The shared scene under Wine passed standard input, pause on foot and in the car, and sensitivity and volume persistence checks.",
     no="Russian layout, pause and cursor behavior on the owner’s Windows PC.", pr=pr(67, 170))
node(id="c-ball", fam="core", t="Ballistics and damage", sub="U-12", st="after", ico="recoil", **{"from": ["c-player"]},
     why="Bullet paths, penetration and damage.",
     ok="Trajectories matched Godot within 2e-5 m (Godot 4.6.2 and dotnet 8).", no="Unity collision layers, holes, sparks, sound and red edge shader.", pr=pr(21))
node(id="c-hud", fam="core", t="HUD and subtitles", sub="U-13", st="after", ico="speech", **{"from": ["c-player"]},
     why="HUD and subtitle logic merged. The audit updated the Godot HUD and mapped screen effect parameters in URP.",
     ok="32 .NET story tests. Audit changes passed all 51 of 51 Godot regression tests.",
     no="uGUI/TMP adapter, manual HUD check, Unity screen effect integration and FPS.", pr=pr(19, 95))
node(id="c-fps", fam="core", t="FPS audit summary", sub="step 9 · summary and checks in main", st="done", ico="check", **{"from": ["c-hud"]},
     why="School, core, audio, summary and seven scripts are in main. Code covers 20 of 21 P0–P3 items. The owner deferred the healing decision.",
     ok="On fresh main, 6 suites and 258 static checks ran without errors. The combined branch passed 51 Godot scenarios.",
     no="Manual in-game acceptance and FPS measurements on PC.", pr=pr(94, 95, 96, 98))

# ---------- Weapons ----------
node(id="wp-key", fam="wpn", t="AK, PM, rifle, PKM, RPG", sub="U-40 · logic", st="after", ico="gun", size="key", **{"from": ["c-player"]},
     why="Firing, recoil, spread, reloads, PKM overheating and the RPG rocket.",
     ok="Weapon states matched Godot tick by tick within 2e-5. Shots matched on tick and parameters. 24 dotnet tests.",
     no="Unity hand animations, flashes, casings and audio. Random spread tested only at the bounds.", pr=pr(32, 36))
node(id="wp-body", fam="wpn", t="Player body and hands", sub="U-41", st="future", ico="person", **{"from": ["wp-key"]}, why="Not started.")
node(id="wp-adapt", fam="wpn", t="Firing and HUD adapter", st="future", ico="reload", **{"from": ["wp-key"]}, why="Input, camera, hand animations, flashes and audio await the shared project (issue #59).")

# ---------- People and AI ----------
node(id="a-bodies", fam="act", t="Bodies and ragdolls", sub="U-31 · rules", st="after", ico="person", size="key", **{"from": ["rubezh"]},
     why="Body pooling, ragdoll freezing and blood rules.",
     ok="tests/bodies scenarios reported failures=0.", no="Rules checked. Numeric comparison with Godot, Unity and physics remain untested.", pr=pr(29))
node(id="a-ai", fam="act", t="Police and crowd AI", sub="U-32", st="after", ico="team", **{"from": ["a-bodies"]},
     a=-107, r=166, why="Police and crowd behavior, school navigation.",
     ok="Three scenarios matched Godot. A wrong seed fails the check.", no="Unity, real actor and navigation.", pr=pr(26))
node(id="a-models", fam="act", t="Crowd clips and logic", sub="U-30 · U-33b, part 1", st="after", ico="person", **{"from": ["a-bodies"]},
     a=-58, r=175, why="Rocketbox clip table and pure C# crowd logic in Assets, including SeatPose, GuestRunner and CrowdSim.",
     ok="Seated pose matched Godot. Part 1 passed 22 .NET tests.",
     no="Humanoid, Animator, Unity scenes, Windows and FPS with 172 actors.", pr=pr(41, 84))
node(id="a-crowd", fam="act", t="Unity crowd adapter", sub="U-33b · next part", st="future", ico="team", **{"from": ["a-models"]},
     a=-65, r=254, why="Issue #90 covers seat data, CrowdDirector, guest views and Animator. Ported logic is already in main.",
     pr=[["Issue #90", "https://github.com/rullina/kvartal01/issues/90"]])
node(id="a-joints", fam="act", t="Bones → PhysX joints", st="after", ico="spring", **{"from": ["a-bodies"]}, a=-13, r=208, why="Rocketbox joint table for ConfigurableJoint (issue #64).",
     ok="An isolated Godot 4.6.2 run on real FBX files passed without errors. Joint data verified.", no="Unity adapter and PhysX ragdoll behavior.", pr=pr(76))
node(id="a-reaction", fam="act", t="Impact response", sub="ARSA and Open Delirium++", st="wip", ico="person", **{"from": ["a-joints"]},
     a=-28, r=310, why="One dummy, two pushes, a fall and recovery. Marks persist on the torso bend and floor until reset.",
     ok="Win64, 0581e7d, D3D11 WARP. 27 PNGs from three views. Torso and floor marks visible in 21 of 21 trials. Reset clears both.",
     no="Decide I-13 after full recording, reporting and manual checks. Rig #219, PR #221 and the B50 trial from #227 remain outside integration. Continuation unconfirmed.",
     pr=pr(126, 221, 227)+issues(219)+[MARKS,
                 ["I-13 handoff", I13_HANDOFF]])
node(id="a-nav", fam="act", t="AI NavMesh", st="after", ico="route", **{"from": ["a-ai"]}, a=-134, r=266, why="Export district and school navigation and connect AI to NavMeshAgent (issue #60).",
     ok="Two Godot 4.6.2 exports matched byte for byte. 37 AdapterCheck tests and 99 AI checks.", no="Unity 6, real NavMesh routes, collision-based baking and updates after destruction.", pr=pr(77))

# ---------- Audio ----------
node(id="s-arch", fam="snd", t="Audio architecture", sub="U-70", st="after", ico="sound", size="key", **{"from": ["godot"]},
     why="Godot bus data, Sfx contract and mix calculations.",
     ok="Matched Godot. Corrupt tables or constants fail the tests.", no="Unity AudioMixer and listening tests.", pr=pr(40))
node(id="s-car", fam="snd", t="Car and helicopter audio", sub="U-71", st="after", ico="car", **{"from": ["s-arch"]},
     a=150, r=197, why="Engine and helicopter sound synthesis.", ok="21 dotnet tests using Godot 4.6.2 vectors.", no="Listen in Unity and on Windows.", pr=pr(23))
node(id="s-wx", fam="snd", t="Weather and footsteps", sub="U-72", st="after", ico="sound", **{"from": ["s-arch"]},
     a=87, r=159, why="Rain, footsteps and muffling. Added 12 clips for wood, glass and gravel. Rain parameters match across engines.",
     ok="The generator reproduces WAV files byte for byte. The Godot footsteps test, 41 AdapterCheck tests and 25 SoundDsp tests passed.",
     no="Unity integration and listening on PC.", pr=pr(23, 96))
node(id="s-player", fam="snd", t="Unity player audio", sub="U-11 · steps, landings, rungs", st="wip", ico="sound", **{"from": ["s-wx", "c-player"]},
     a=73, r=262, why="PlayerFootsteps connects player events to the audio service.",
     ok="40 AdapterCheck tests. The owner accepted the standalone three-surface test ground. Win64 under Wine loaded courtyard and vehicle WAVs.",
     no="Listen to the current shared scene mix on Windows.", pr=pr(87, 140, 159))
node(id="s-yar", fam="snd", t="Yarik’s voice", sub="recorded by the owner", st="future", ico="speech", **{"from": ["s-arch"]},
     a=12, r=197, why="Only the owner voices Yarik. Never substitute synthetic speech. Keep recording slots and subtitles. Preserve Yarik’s harsh language and profanity.")

# ---------- School ----------
node(id="d-key", fam="dest", t="Destructible school", sub="U-23 · logic", st="after", ico="wall", size="key", **{"from": ["room"]},
     why="Godot destruction logic for walls, glass and debris.",
     ok="dotnet test passed 38 of 38.", no="Unity body physics, particles, frame time with 260 bodies and exact Godot random values.", pr=pr(28))
node(id="d-fire", fam="dest", t="Fire and smoke", sub="U-24", st="after", ico="flame", **{"from": ["d-key"]},
     why="Simulate fire and smoke after an explosion in 203.",
     ok="225 steps (45 s) across two scenarios matched Godot exactly on burning cell count and ignition order, with smoke within 1e-8.", no="Unity, effects and FPS.", pr=pr(20))
node(id="d-doors", fam="dest", t="Doors and hatch", sub="U-25", st="after", ico="door", **{"from": ["d-key"]},
     why="Shooting doors off with a burst, hatch and interaction.",
     ok="16 tests. Godot vector export is repeatable.", no="Unity colliders and layers. LidBurst checked against rules only, without vectors.", pr=pr(31))
node(id="d-fx", fam="dest", t="Blasts, debris, smoke", sub="U-60", st="after", ico="flame", **{"from": ["d-key"]},
     why="Data for particles, lights, shake and blast rings.",
     ok="7,646 checks, 0 errors. Parameters matched Godot within 2e-5.", no="Smoke and soot noise, Unity and particle budget.", pr=pr(43))

# ---------- PhysX and cloth ----------
node(id="p-key", fam="phys", t="Fracture data", sub="stage 2 · preparation", st="after", ico="wall", size="key", **{"from": ["d-key"]},
     why="JSON for materials, glass and furniture plus IFractureProvider for later PhysX integration.",
     ok="Data reflects owner decisions on glass and wall stages. 525 .NET checks passed after edits.",
     no="PhysX adapter, fragment preparation and Unity and Windows checks.", pr=pr(51, 91))
node(id="p-cloth", fam="phys", t="Cloth in room 203", sub="stage 3 · framework", st="after", ico="glass", **{"from": ["p-key"]}, a=130, r=155, why="Test the curtain in classroom 203 first, then the flag. The owner chooses built-in Cloth, Obi or another package. Issue #65.",
     ok="Tulle settings matched the Godot export. The .NET data and stub test and 16 PowerShell checks passed.",
     no="Cloth simulation, collisions and frame timing on PC.", pr=pr(75))
node(id="p-pen", fam="phys", t="Penetration and ricochets", st="future", ico="recoil", **{"from": ["p-key"]}, a=11, r=233, why="PhysX materials and layers for penetration and ricochets. Stage 2, not started.")

# ---------- Vehicles ----------
node(id="t-key", fam="tech", t="Driving the Niva", sub="U-51 · shared route", st="wip", ico="car", size="key", **{"from": ["rubezh"]},
     why="Niva chassis acceleration, braking, turning and roll.",
     ok="The rig met acceleration, braking, turn radius and roll targets. CourtyardNiva verified entry, cameras, stopping and exit.",
     no="М4 includes driving feel on the owner’s PC.", pr=pr(24, 148, 169))
node(id="t-dmg", fam="tech", t="Niva damage", sub="U-52 · W-03 in shared scene", st="wip", ico="spring", **{"from": ["t-key"]},
     a=167, r=231, why="Adapter U-52 links body deformation and glass damage to PhysX contacts.",
     ok="М4 passed deformation and reset. W-03 verified initial and repeat glass damage and restoration.",
     no="Manual Windows rerun after #198.",
     pr=pr(44, 166, 174, 198, 225)+[["М4 and W-03 rerun", M4_LOG]])
node(id="t-pol", fam="tech", t="Police and helicopters", sub="U-53 · adapter in main", st="after", ico="car", **{"from": ["t-key"]},
     a=97, r=235, why="Pure logic and Unity adapter for police cars and helicopters merged.",
     ok="Linux passed 8 adapter tests on stubs and 25 logic tests with Godot vectors.",
     no="Prefab assembly, routes, collisions, effects, FPS and sound in Unity on PC.", pr=pr(42, 93))
node(id="t-vis", fam="tech", t="Vehicle visuals", sub="U-50", st="future", ico="car", **{"from": ["t-key"]}, a=26, r=207, why="Models and swapping. Not started.")

# ---------- Story and Yarik ----------
node(id="st-key", fam="story", t="Prologue and opening", sub="U-81 · beats and lines", st="after", ico="film", size="key", **{"from": ["rubezh"]},
     why="Prologue beats and dialogue. Lines in SCENARIO.md remain drafts until the owner approves them.",
     ok="53 tests. Dialogue matched word for word and transition thresholds matched prologue.gd and lines.gd.", no="Unity, visuals and beat cameras.", pr=pr(27))
node(id="st-free", fam="story", t="Free-roam Niva arrival", sub="U-81 · scene hookup pending", st="after", ico="car", **{"from": ["st-key"]},
     a=172, r=187, why="The shared project includes the free-roam opening model and ArrivalView for the approach, trunk and control handoff.",
     ok="389 C# checks, 21 Godot export frames matched byte for byte and compilation against the Unity API.",
     no="Wire the host and cameras into the shared scene. Run real EditMode and Win64 checks.", pr=pr(50))
node(id="st-tl", fam="story", t="Timeline and cutscenes", sub="U-80", st="after", ico="film", **{"from": ["st-key"]},
     a=115, r=218, why="Cutscene timeline engine.", ok="dotnet test passed 32 of 32.", no="Unity adapter (input, uGUI/TMP) and sound.", pr=pr(19))
node(id="st-yar", fam="story", t="Yarik’s actions", sub="U-82", st="after", ico="person", **{"from": ["st-key"]},
     a=54, r=285, why="Squad leader Yarik’s actions and guidance.",
     ok="Leader matched the Godot golden trace (windows, ducking, 119 windows).", no="Unity untested. Yarik’s model and yarik_gun.gd remain unported.", pr=pr(25))
node(id="st-ep", fam="story", t="Earlier school episode", sub="U-83 · history", st="locked", ico="school", **{"from": ["st-key"]},
     a=16, r=230, why="Godot history. The current school is a free sandbox with adult NPCs. The story sequence after entry is excluded.")

# ---------- Courtyard demo (F1 / #160 + #161) ----------
node(id="demo-f1", fam="demo", t="Shared F1 demo", sub="PR #160 + #161 · Win64 ZIP", st="wip", ico="car", size="key",
     **{"from": ["rubezh", "f-proj"]},
     why="First shared Win64 prototype in CourtyardNiva. Post-F1 sandbox work continues in М1–М4.",
     steps=["01-B courtyard (#156)", "02-C Niva (#148)", "03-D1 PM (#150, #161)", "04-D2 SWAT/window (#157)", "05-E/E2 audio (#149–#159)", "07-F2 owner acceptance"],
     ok="Wine 11.0 ran the route twice in #160 (5dc263c). In #161 (ec86bf9), EditMode passed 56/57 including all 6 D1RangeTest cases and built Kvartal01-F1-ec86bf9-Win64.zip.",
     no="First launch details, audio and FPS were not recorded. М0 tracks the jump after falling.",
     pr=pr(160, 161, 162, 164, 165) + [["F1 build", f"{REPO}/actions/runs/50421733949"]])
node(id="demo-b", fam="demo", t="01-B · Courtyard", sub="DemoYard · #156", st="wip", ico="yard",
     **{"from": ["demo-f1"]}, a=-164, r=222,
     why="Daylit residential courtyard for driving the Niva and testing targets.",
     ok="27 EditMode tests passed. Standalone Win64 drive verified under Wine with 9 frame pairs.",
     no="Manual CourtyardNiva acceptance covers shared courtyard visuals.",
     pr=pr(156, 160))
node(id="demo-c", fam="demo", t="02-C · Niva", sub="NivaPilot · #148", st="wip", ico="car",
     **{"from": ["demo-f1"]}, a=-124, r=216,
     why="Enter, accelerate, turn, switch cameras, stop and regain control on foot.",
     ok="Pilot merged. Unity CI passed 22 EditMode tests including 5 for NivaPilot. Driving and both cameras passed in the shared scene under Wine.",
     no="Check weight, steering and camera feel on the shared route on the owner’s PC.",
     pr=pr(148))
node(id="demo-d1", fam="demo", t="03-D1 · PM and hands", sub="#150 · grip fix #161", st="wip", ico="gun",
     **{"from": ["demo-f1"]}, a=-85, r=184,
     why="On foot, see the PM in hand, fire, aim and reload. #161 fixed glTFast hand rotation, the attachment bone and spare magazine.",
     ok="#161 passed 6/6 D1RangeTest cases (including PreparedMakarovSitsForwardInHandsWithoutFloatingSpareMagazine), 16/16 dotnet tests and the Win64 build.",
     no="Inspect grip and animations in the current Windows build.",
     pr=pr(150, 160, 161))
node(id="demo-d2", fam="demo", t="04-D2 · SWAT and window", sub="reactions and marks · #157", st="wip", ico="person",
     **{"from": ["demo-d1"]}, a=-62, r=265,
     why="SWAT officer, physical reactions, marks on a moving mesh, breakable window and reset.",
     ok="Added to F1 (#160). Two route runs under Wine showed hits, shards and SWAT response.",
     no="The owner noticed the fighter jump position after falling. D2 test and U-30 fixes reached F1 via #162.",
     pr=pr(157))
node(id="demo-e", fam="demo", t="05-E/E2 · Audio", sub="#149–#159", st="wip", ico="sound",
     **{"from": ["demo-f1"]}, a=-26, r=208,
     why="Courtyard ambience, footsteps, Niva and combat sounds load WAVs in Win64 with a synthesis fallback.",
     ok="#159 passed 36/36 Unity tests. Wine loaded 6/6 courtyard and vehicle WAVs plus 7 combat clips from 5 WAVs.",
     no="Assess ambience, footsteps and Niva sounds through headphones on the current Windows build.",
     pr=pr(149, 151, 152, 154, 158, 159, 160))
node(id="demo-f2", fam="demo", t="07-F2 · Acceptance", sub="owner launched F1", st="wip", ico="eye",
     **{"from": ["demo-f1"]}, a=0, r=330,
     why="The owner launched F1 and reported everything worked except one character’s behavior after a fall.",
     ok="Owner’s manual F1 launch.",
     no="The fighter gets up and jumps position after a fall. Exact local SHA, FPS and audio were not separately recorded.",
     pr=pr(160, 161, 162))

# ---------- Free-roam sandbox milestones ----------
node(id="hz-m0", fam="hz", t="М0 · Stable F1", sub="fix in main", st="wip", ico="flag", size="key",
     **{"from": ["demo-f2"]},
     why="A living fighter gets up where he fell without jumping position. A disabled fighter stays down. Reset restores the scene.",
     ok="The owner launched F1. #160 is in main. The regression test for rising in place after body displacement passed Unity EditMode in #164.",
     no="The jump appeared during manual F1 play. The owner has yet to confirm this exact case after the fix.", pr=pr(160, 162, 164))
node(id="hz-m1", fam="hz", t="М1 · Yard and school", sub="enter, leave and drive away freely", st="wip", ico="school",
     **{"from": ["hz-m0"]}, a=-145, r=216,
     why="Shared courtyard, drive and walkable interior. Enter, leave, get into the Niva and drive away at any time.",
     ok="Shared scene in main. Both М4 runs under Wine confirmed entry, exit, boarding and driving. The owner launched CourtyardNiva on Windows.",
     no="Complete the full route on the build selected for manual acceptance.",
     pr=pr(166, 169, 181)+[["М4 rerun", M4_LOG]])
node(id="hz-m2", fam="hz", t="М2 · NPCs and physics", sub="adult test characters", st="wip", ico="person",
     **{"from": ["hz-m1"]}, a=-105, r=216,
     why="Check passage near test NPCs, the window, door, props and reset in the shared scene.",
     ok="Three adult NPCs and a movable crate are in main. Walking around them, pushing the crate and resetting passed under Wine. #181 includes NPC fixes from #202.",
     no="Repeat interactions and fixed #196 cases on the owner’s Windows PC.",
     pr=pr(166, 172, 177, 181, 202, 265)+issues(196))
node(id="hz-m3", fam="hz", t="М3 · Niva damage", sub="contacts and cumulative damage", st="wip", ico="car",
     **{"from": ["hz-m1"]}, a=-25, r=216,
     why="Test impact damage to bodywork and windows, repeat collisions and Niva restoration.",
     ok="М4 confirmed light and hard impacts, cumulative deformation, two W-03 glass states and B reset. The owner confirmed overall damage behavior on Windows.",
     no="Retest impacts, camera and stability on Windows after #198.",
     pr=pr(166, 174, 181, 198, 217, 225)+[["М4 and W-03 rerun", M4_LOG]])
node(id="hz-m4", fam="hz", t="М4 · Win64 acceptance", sub="Wine passed · Windows pending", st="next", ico="check",
     **{"from": ["hz-m2", "hz-m3"]}, a=-65, r=216,
     why="Run the full route twice on the owner’s PC. Record build SHA, controls, sound and frame time.",
     ok="The М4 report confirmed 30 of 30 checkpoints on d2ea8dc. Win64 3a8bb8e with the crate check fix repeated both runs under Wine 10. W-03 and B passed. The check fix merged in #265.",
     no="Native acceptance of the full scene, controls, headphone audio and FPS on the owner’s GPU. М2 and М3 results await acceptance.",
     pr=pr(169, 217, 225, 265)+[["Wine rerun", M4_LOG], ["Acceptance route", f"{REPO}/blob/main/docs/unity/courtyard-niva-demo.md#м4--два-прохода-песочницы"]])

# Separate test grounds. Handoff status and change boundaries come from PRs and the owner.
node(id="steps-140", fam="snd", t="#140 · Footstep test", sub="I-20 · accepted on Windows", st="done", ico="sound",
     **{"from": ["s-player"]}, a=-57, r=202,
     why="Check that footsteps sound distinct on three surfaces and stop when stationary.",
     ok="Unity EditMode 65/65. On Windows 5f213e6 the owner distinguished three surfaces and confirmed silence at rest.",
     no="Test ground used placeholder sounds. Shared scene audio is a separate check.",
     pr=pr(140)+[["Owner acceptance", f"{REPO}/pull/140#issuecomment-7873908670"]])
node(id="checkpoint-141", fam="core", t="#141 · Checkpoint", sub="I-24 · accepted after restart", st="done", ico="pc",
     **{"from": ["c-state"]}, a=121, r=235,
     why="Restore position and camera orientation at station B with an isolated save.",
     ok="Unity EditMode 66/66. After restart on 81efa9e the owner confirmed exact position, view direction and a separate save. Shared demo pause merged separately.",
     pr=pr(141, 170)+[["Owner acceptance", f"{REPO}/pull/141#issuecomment-7873908968"]])
node(id="props-115", fam="phys", t="#115 · Window and props", sub="SandboxPhysics · separate scene", st="wip", ico="glass",
     **{"from": ["p-key"]}, a=-71, r=214,
     why="Window, physics props and reset. Integration is in main.",
     ok="Three cycles passed on the separate test ground and Win64 built. The shared scene crate passed two М4 cycles.",
     no="М2 still covers visuals and interaction on PC.", pr=pr(115, 166, 265))

# I-13 · separate comparison rigs
node(id="i13-capture", fam="act", t="Replays from both sides", sub="#235 · paired A/B runs", st="wip", ico="film",
     **{"from": ["a-reaction"]}, a=-99, r=320,
     why="Record comparable A/B runs on both physics systems and check against runs without recording.",
     ok="At 3a8bb8e all 84 rows matched with recording. A building blocked both cameras in a direct impact. The cameras moved closer to the road.",
     no="At 18677ba, 0/3,760 views blocked. Free driving toward both fighters on Windows remains.",
     pr=issues(235,279)+[VIEW_LOG,CAMERAS, ["Handoff snapshot", I13_HANDOFF]])
node(id="i13-matrices", fam="act", t="Angled impacts", sub="Drive · #231 · #232 · #264", st="wip", ico="car",
     **{"from": ["a-reaction"]}, a=-52, r=339,
     why="Compare movement during play tests, contact data and the approaches of ARSA Standalone and Open Delirium++ separately.",
     ok="The 3a8bb8e handoff confirmed 24 carStudy runs and two exchanges. Independent review #264 delivered.",
     no="The 16.07 m drive passed. Two series of 150 and 144 rows matched earlier results. PR #283 checked five workstreams. Choice pending PC tests.",
     pr=pr(230,283)+issues(231, 232, 264, 274)+[CAMERAS, ["Handoff snapshot", I13_HANDOFF]])
node(id="i13-input", fam="act", t="Aim and movement", sub="#269 · Windows pending", st="next", ico="pc",
     **{"from": ["a-reaction"]}, a=15, r=322,
     why="Check controls and reset on both physics systems in full Win64.",
     ok="Both windowed Wine/X11 runs passed at 3a8bb8e. The lead received and checked package #269.",
     no="Input feel, audio and FPS remain open on the owner’s Windows PC.",
     pr=issues(233, 269)+[["Receipt of #269", f"{REPO}/issues/203#issuecomment-7912870082"]])
node(id="i13-report", fam="act", t="Engine choice", sub="#284 · choice pending", st="next", ico="check",
     **{"from": ["i13-capture", "i13-matrices"]}, a=37, r=342,
     why="Combine recordings, measurements and limitations in one offline report for the owner.",
     ok="Build #284 at 3a8bb8e delivered in Kvartal-I13-Win64-Ready.zip. PR #291 at 95bd95b added -kvDuo mode.",
     no="Лизок is checking the route after free drives under Wine. The owner chooses ARSA Standalone or Open Delirium++ after Windows testing.",
     pr=issues(213,235,268,284)+pr(283,291)+DUO+[WIN_LOG]+[["Receipt of #268", f"{REPO}/issues/203#issuecomment-7912758646"], ["Team handoff", I13_HANDOFF]])

# Build checks and related work
node(id="bugs-196", fam="hz", t="#196 · Retest fixes", sub="NPCs, camera and Niva · Windows", st="wip", ico="gear",
     **{"from": ["hz-m2", "hz-m3"]}, a=-137, r=301,
     why="Recheck findings from the native CourtyardNiva launch. Test every case on the same SHA.",
     ok="#198 fixed the camera, optics and vehicle stability. NPC fixes #202 merged into main via #181. Windows EditMode and automated Wine runs are available.",
     no="Issue #196 remains open. Repeat on Windows after both sets of fixes.",
     pr=issues(196)+pr(181, 198, 202)+[["Owner’s first launch", f"{REPO}/pull/181#issuecomment-7873909329"]])
node(id="w11-frame", fam="hz", t="W-11 · Frame timing", sub="#214 closed · PC timing needed", st="done", ico="eye",
     **{"from": ["hz-m4"]}, a=-108, r=308,
     why="Collect frame time series for walking, driving and impacts on two М4 runs.",
     ok="Measurement and report merged in #217 and #225. Confirmed Wine capture and 16 Python tests. Issue #214 closed.",
     no="Measure performance on the owner’s GPU during manual М4 acceptance.",
     pr=issues(214)+pr(217, 225))
node(id="camera-215", fam="core", t="I-05 · Window focus", sub="#215 · accepted on Windows", st="done", ico="eye",
     **{"from": ["c-player"]}, a=150, r=302,
     why="Prevent camera jumps on Alt+Tab and mouse recapture.",
     ok="Fix #216 in main. The owner confirmed a smooth return on Win64 369fc70.",
     pr=issues(215)+pr(216)+[["Owner check", f"{REPO}/issues/215#issuecomment-7883396483"]])
node(id="win64-259", fam="fnd", t="#259 · Win64 release", sub="PR open · CI passed", st="wip", ico="cloud",
     **{"from": ["f-ci"]}, a=-140, r=295,
     why="Add explicit manual Win64 publishing and build transfer.",
     ok="The branch passed CI on the third attempt.",
     no="PR #259 is open. The publishing changes have yet to reach main.",
     pr=pr(259)+[["Branch CI", f"{REPO}/actions/runs/50790138671/attempts/3"]])
node(id="atlas-live-tools", fam="fnd", t="Atlas Live and teams", sub="Pages, handoff and package receipt", st="done", ico="systems",
     **{"from": ["f-status"]}, a=-41, r=330,
     why="Show the journal and team status. Keep handoffs and results when the lead changes.",
     ok="Main snapshot and Atlas 2 backup published. Unified teams, package receipt, current name prompt and team retention on handoff merged. Check #272 passed on Pages.",
     no="Open PR #224 describes the earlier handoff protocol.",
     pr=pr(224, 258, 261, 266, 267, 270, 271, 272)+[["Pages check", f"{REPO}/issues/203#issuecomment-7912993894"]])
node(id="onboarding-246", fam="fnd", t="Contributor onboarding", sub="Unity by default · #246 open", st="wip", ico="folder",
     **{"from": ["r-first", "atlas-live-tools"]}, a=-11, r=345,
     why="Guide newcomers to Unity, FirstRun and the Atlas journal.",
     ok="README, START-HERE and handoff now point to Unity. Added #203 to the Unity handoff.",
     no="The separate CONTRIBUTING.md link from #246 remains open.",
     pr=issues(246)+pr(243, 244, 247, 248, 250, 252))
node(id="asset-finalists", fam="tech", t="Assets after М4", sub="shortlisted · A/B pending", st="future", ico="layers",
     **{"from": ["t-dmg"]}, a=127, r=248,
     why="Compare candidates in one build against accepted baselines. Start with NPC animations, then Niva bodywork and glass.",
     ok="Preliminary list based on source files, logs and package documentation.",
     no="Native comparison and adoption decision pending. The assets repository tracks separate Physics Lab import.",
     pr=[["Assets and physics tests", f"{REPO}/blob/main/docs/HANDOFF.md#ассеты-тестовые-стенды-и-сборки"]])
node(id="tavda-atlas", fam="world", t="Tavda · geometry", sub="Q01.8 · 5 of 10 checks", st="wip", ico="route",
     **{"from": ["w-dist"]}, a=63, r=261,
     why="The related repository tracks grid geometry, terrain and data provenance.",
     ok="Q01 verified on Win64 and PhysX at 0c8ed0f. Source attribution check in main.",
     no="The Tavda plan tracks in-game visuals and outstanding terrain checks.",
     pr=[["Tavda Atlas link", f"{REPO}/blob/main/docs/map/UPDATE.md#отдельный-каталог"]])

# Readiness applies only to the listed action. Missing data means unknown.
# result identifies an available output even if the node is still in progress.
shared_docs = ["docs/unity-board.html", "docs/unity/status.md"]
def check(action, *areas, needs=()):
    return dict(action=action, needs=list(needs), areas=list(areas), readOnly=True, scene="CourtyardNiva")

work = {
    "hz-m2": check("On the owner’s Windows PC, retest walking past NPCs, the window, doors, props and reset",
                   "NPCs and ragdolls", "Interior and props"),
    "hz-m3": check("On the owner’s Windows PC, repeat light and hard impacts and check glass and reset",
                   "Niva and collisions"),
    "hz-m0": check("Repeat the fighter’s fall and recovery after #164", "NPCs and ragdolls", needs=["demo-f2"]),
    "hz-m1": check("Walk through the school, return to the Niva and drive out", "Walk and drive out", "Interior and props"),
    "demo-d1": check("Inspect PM grip and reload after #161", "Hands and PM", needs=["demo-f1"]),
    "demo-e": check("Listen to the courtyard, footsteps and Niva through headphones on Windows", "Audio channels", needs=["demo-f1"]),
    "hz-m4": check("Run the route twice on one Win64 build and record SHA, controls, audio and frame time",
                   "Walk and drive out", "Interior and props", "NPCs and ragdolls",
                   "Niva and collisions", needs=["hz-m2", "hz-m3"]),
    "props-115": dict(action="Connect window, props and reset", needs=[], result="Prefabs in shared scene",
                      areas=["SandboxPhysics/", *shared_docs], scene="CourtyardNiva"),
    "bugs-196": check("On Windows, recheck #196 after #181 and #198",
                      "NPCs and ragdolls", "Niva and collisions"),
    "w11-frame": dict(action="Capture frame times on two М4 runs", needs=[], areas=["Frame timing"]),
    "a-reaction": dict(action="Compare physical reactions on test rigs", needs=[],
                       result="Received ARSA and Open Delirium++ recordings"),
    "i13-capture": dict(action="Check free driving from both sides",
                        needs=[], assigned=True, team="I-13 team",
                        areas=["tools/unity-i13/film/", "I-13 capture"]),
    "i13-matrices": dict(action="Compare impacts in two-fighter mode",
                         needs=[], assigned=True, team="I-13 team",
                         areas=["tools/unity-i13/", "I-13 matrices"], livePR=230),
    "i13-input": dict(action="Check aim after restart", needs=[],
                      result="Package #269 received",
                      areas=["I-13 input", "I-13 reset"], scene="Стенд I-13", readOnly=True),
    "i13-report": dict(action="Compare engines on Windows",
                       needs=["i13-capture", "i13-matrices"], wait="Manual Windows acceptance", areas=["tools/unity-i13/film/", "I-13 report"]),
    "win64-259": dict(action="Check manual publishing conditions", needs=[], livePR=259,
                      wait="Continuation of #259 unconfirmed",
                      areas=[".github/workflows/", "tools/unity-i13/"]),
    "asset-finalists": dict(action="Compare shortlisted assets with the same build and settings", needs=["hz-m4"],
                            areas=["NPC assets", "Niva assets"]),
    "demo-f1": dict(action="F1 build available for testing", needs=[], result="Win64 build"),
    "demo-f2": dict(action="First launch revealed a fighter position jump", needs=["demo-f1"], result="First launch report"),
}

# Branch placement groups tasks. Only needs creates dependency arrows.
branches = [
    dict(title="Sandbox", label="Shared scene", note="Route completed twice", icon="school",
         tasks=["hz-m1", "hz-m2", "hz-m3"], target="hz-m4"),
    dict(title="Character physics", label="ARSA and Open Delirium++", source="a-reaction",
         tasks=["i13-capture", "i13-matrices", "i13-input"], target="i13-report"),
    dict(title="Build checks", label="Windows acceptance", note="Bugs, frame time and audio",
         icon="systems", tasks=["bugs-196", "w11-frame", "demo-e"]),
]


# Viewer labels and links to work nodes. Trial measurements live in decision.
decision["plan"] = {
    'plan-root': {'scene': 'district',
     'badges': [['3 active tracks', 'blue']],
     'player': 'A personal project to move the game to a new engine. Three tracks are active — the courtyard and Niva, character '
               'physics selection and how the game feels.',
     'done': 'Launch, menus, daylight, classroom 203, a checkpoint, footsteps on 3 surfaces and window focus recovery are ready.',
     'now': 'Test two physics engines, fix Niva prompts and run the entire courtyard route on your PC.',
     'links': ['yard-overview', 'phys-overview', 'feel-overview'],
     'node': 'demo-f1',
     'atlasRef': 'sp-yard',
     'title': 'Kvartal 01',
     'sub': '3 active tracks',
     'updated': '2026-12-22'},
    'yard-overview': {'scene': 'courtyard',
     'badges': [['Automated checks passed', 'green'], ['PC pending', 'amber']],
     'player': 'In the first playable area, enter the courtyard, cross the school, meet three people and drive the Niva.',
     'done': 'Automated tests crossed the school twice and passed all 30 courtyard checks. A separate trial covered entering the '
             'Niva, turning in reverse, exiting and walking back. Preliminary radius 4.37 m.',
     'now': 'The regular Windows build has a separate check. In-car prompts await the next build.',
     'links': ['yard-school', 'yard-niva', 'yard-hud', 'yard-pc'],
     'node': 'demo-b',
     'atlasRef': 'demo-b',
     'title': 'Courtyard, school and Niva',
     'sub': 'First playable scene',
     'updated': '2026-12-22'},
    'phys-overview': {'scene': 'physics',
     'badges': [['Choice pending', 'amber']],
     'player': 'Hits, pushes, vehicle impacts and falls should feel real. We shortlisted two standalone engines from 23 options — '
               'ARSA and Open++.',
     'done': 'Results matched with and without recording. Windows tests confirmed controls and hits on both fighters.',
     'now': 'Neither engine got the fighter up after a hard impact. Recovery after a nonfatal hit is a separate test. The owner '
            'chooses after Windows checks.',
     'links': ['phys-t-pistol', 'phys-t-duel', 'phys-t-niva', 'phys-t-fall', 'phys-pc'],
     'node': 'a-reaction',
     'atlasRef': 'a-reaction',
     'title': 'Character physics',
     'sub': 'ARSA vs Open++',
     'lab': True,
     'updated': '2026-12-22'},
    'feel-overview': {'scene': 'feel',
     'badges': [['Partly accepted', 'green'], ['PC pending', 'amber']],
     'player': 'Footsteps, a responsive window, steady frame rates and clear sound bring the world to life.',
     'done': 'Footsteps on three surfaces, window focus recovery and the checkpoint passed PC acceptance.',
     'now': 'Assess smoothness and the courtyard audio mix on your PC.',
     'links': ['feel-steps', 'feel-perf', 'feel-pc'],
     'node': 'demo-e',
     'atlasRef': 'demo-e',
     'title': 'Audio and smoothness',
     'sub': 'How movement feels',
     'updated': '2026-12-20'},
    'yard-school': {'scene': 'courtyard',
     'badges': [['Completed twice', 'green']],
     'player': 'The player can enter the school, follow the route, return to the courtyard and drive out in the Niva without getting '
               'stuck.',
     'done': 'Two automated runs covered the full route.',
     'now': 'Include this in the final playthrough on your PC.',
     'links': ['yard-pc'],
     'node': 'hz-m1',
     'atlasRef': 'hz-m1',
     'title': 'Through the school',
     'sub': 'Entry, yard and exit passed',
     'st': 'done',
     'updated': '2026-12-22'},
    'yard-niva': {'scene': 'courtyard',
     'badges': [['30 of 30', 'green']],
     'player': 'Three people respond to you, the window and crate work, and the Niva dents, breaks glass and resets.',
     'done': 'Automated tests passed 30 of 30 scene checkpoints and damage reset.',
     'now': 'Awaiting a full courtyard playthrough on a regular PC.',
     'links': ['yard-pc', 'phys-overview'],
     'node': 'hz-m2',
     'atlasRef': 'hz-m2',
     'title': 'People, crate and dents',
     'sub': 'Three people and damage',
     'st': 'done',
     'updated': '2026-12-21'},
    'yard-hud': {'scene': 'courtyard',
     'badges': [['Fix deferred', 'amber']],
     'player': 'Controls and speed should be clear when the player enters the car.',
     'done': 'The blank bars have a confirmed cause. The old system font fails to load and the backup pause font lacks the dot '
             'character.',
     'now': 'Fix queued for the next build.',
     'links': ['yard-pc'],
     'node': 'c-hud',
     'atlasRef': 'c-hud',
     'title': 'Niva cabin prompts',
     'sub': 'Fix in the next build',
     'st': 'active',
     'updated': '2026-12-21'},
    'phys-t-pistol': {'scene': 'physics',
     'badges': [['Input tested on PC', 'blue']],
     'player': 'A pistol hit should immediately disrupt the pose, leave visible marks on the body and floor and reset cleanly on '
               'replay.',
     'done': 'Windows tests confirmed hits on both fighters and the end face, the strike, reset and blocked fire during pause.',
     'now': 'ARSA missed the head edge twice after reset. Open++ registered chest instead of shoulder twice at the boundary. Audio '
            'testing continues.',
     'links': ['phys-pc'],
     'node': 'i13-input',
     'atlasRef': 'i13-input',
     'trial': 'pistol',
     'st': 'active',
     'updated': '2026-12-22'},
    'phys-t-duel': {'scene': 'physics',
     'badges': [['Automated check', 'blue']],
     'player': 'Two fighters trade punches. The first stops at the blocking glove, the second breaks through and knocks the opponent '
               'back. A sidestep avoids a hit.',
     'done': 'Automated checks confirmed both exchanges, the block and the sidestep.',
     'now': 'Compare how weight and impact recoil feel in both engines during play.',
     'links': ['phys-pc'],
     'node': 'a-joints',
     'atlasRef': 'a-joints',
     'trial': 'duel',
     'st': 'active',
     'updated': '2026-12-22'},
    'phys-t-niva': {'scene': 'physics',
     'badges': [['View fixed', 'blue']],
     'player': 'The camera should show the vehicle impact without walls in the way. The body should stay above the hood.',
     'done': 'The cameras moved closer to the road. The building no longer blocks the impact.',
     'now': 'On side impact Open++ touches the thigh while ARSA leaves a gap. Choice pending.',
     'links': ['phys-pc'],
     'node': 'i13-capture',
     'atlasRef': 'i13-capture',
     'trial': 'niva',
     'st': 'active',
     'updated': '2026-12-22'},
    'phys-t-fall': {'scene': 'physics',
     'badges': [['Your input', 'amber']],
     'player': 'After a hard hit the character should naturally lose balance, slide on asphalt and get up.',
     'done': 'The regular scene’s recovery jerk was fixed. Sliding is visible on the asphalt.',
     'now': 'Neither engine got the fighter up after a hard vehicle impact. Windows testing of recovery after a nonfatal hit '
            'continues.',
     'links': ['phys-pc'],
     'node': 'a-bodies',
     'atlasRef': 'a-bodies',
     'trial': 'fall',
     'st': 'owner',
     'updated': '2026-12-22'},
    'feel-steps': {'scene': 'feel',
     'badges': [['Accepted on PC', 'green']],
     'player': 'Footsteps change on asphalt, dirt and flooring. Controls return smoothly after switching windows.',
     'done': 'The owner accepted both checks on a real PC.',
     'now': 'Done.',
     'links': ['feel-pc'],
     'node': 'steps-140',
     'atlasRef': 'steps-140',
     'title': 'Steps and window focus',
     'sub': 'Three surfaces and window switching',
     'st': 'done',
     'updated': '2026-12-20',
     'accepted': True},
    'feel-perf': {'scene': 'feel',
     'badges': [['In progress', 'blue']],
     'player': 'Stutters stand out during turns and impacts.',
     'done': 'The automatic frame timing tool is ready.',
     'now': 'Only a live run on your GPU can establish actual smoothness.',
     'links': ['feel-pc'],
     'node': 'w11-frame',
     'atlasRef': 'w11-frame',
     'title': 'Frame timing',
     'sub': 'Counter ready to test',
     'st': 'active',
     'updated': '2026-12-20'},
    'feel-pc-node': {'scene': 'feel',
     'badges': [['After the courtyard', 'amber']],
     'player': 'Listen to the engine, impacts and courtyard together and retest earlier fixes.',
     'done': 'Scene ready for listening.',
     'now': 'Test on PC during the courtyard playthrough.',
     'links': ['feel-pc'],
     'node': 's-car',
     'atlasRef': 's-car',
     'title': 'Courtyard sound and retests',
     'sub': 'Car, yard and retests',
     'st': 'future',
     'updated': '2026-12-20'},
    'yard-pc': {'scene': 'courtyard',
     'badges': [['Your input', 'amber']],
     'player': 'The final playthrough of the full first scene checks that the school, people and Niva work reliably together.',
     'done': 'All preliminary automated checks passed.',
     'now': 'Complete the entire courtyard route twice on your usual PC.',
     'links': ['next-district', 'next-assets'],
     'node': 'hz-m4',
     'atlasRef': 'hz-m4',
     'title': 'Courtyard PC review',
     'sub': 'Two full scene runs',
     'badge': 'Your input',
     'updated': '2026-12-21'},
    'phys-pc': {'scene': 'physics',
     'badges': [['Your input', 'amber']],
     'player': 'Judge weight, sound and smoothness in person. You make the final choice between ARSA and Open++.',
     'done': 'Build delivered with Tab switching. Windows checks with two fighters confirmed controls, hits, reset and pause.',
     'now': 'Recovery after a nonfatal hit, routes, audio and smoothness remain. Decide after your Windows checks. Recreating the '
            'original demos is future work.',
     'links': ['next-combat', 'next-district'],
     'node': 'i13-report',
     'atlasRef': 'i13-report',
     'title': 'Choose engine on PC',
     'sub': 'Tab switches engines',
     'badge': 'Your input',
     'lab': True,
     'engs': True,
     'updated': '2026-12-22'},
    'feel-pc': {'scene': 'feel',
     'badges': [['After the courtyard', 'amber']],
     'player': 'Check sound, controls and smoothness for anything that gets in the way.',
     'done': 'Footsteps on three surfaces and window focus recovery have passed acceptance.',
     'now': 'The courtyard mix, frame timing and retesting earlier fixes remain.',
     'links': ['next-assets'],
     'node': 's-player',
     'atlasRef': 's-player',
     'title': 'Gameplay feel',
     'sub': 'Yard sound, frames and retests',
     'badge': 'After the courtyard',
     'updated': '2026-12-20'},
    'next-district': {'scene': 'district',
     'badges': [['In code', 'indigo']],
     'player': 'Beyond the courtyard, the player will drive into a full residential district based on a real map of Tavda.',
     'done': 'Building positions and shapes are ready. Street views at eye level remain untested.',
     'now': 'Integrate into the shared scene after courtyard acceptance and physics selection.',
     'links': ['yard-pc', 'phys-pc'],
     'node': 'w-dist',
     'atlasRef': 'cl-world',
     'title': '132 homes and Tavda',
     'sub': 'Streets near the school',
     'badge': 'In code',
     'updated': '2026-12-17'},
    'next-combat': {'scene': 'world_next',
     'badges': [['In code', 'indigo']],
     'player': 'AK, PKM, RPG, destructible school walls, fire, smoke, patrol cars and helicopters.',
     'done': 'Basic logic for these systems is already in place.',
     'now': 'Wait for physics selection to avoid rebuilding twice.',
     'links': ['phys-pc'],
     'node': 'wp-key',
     'atlasRef': 'cl-weapons',
     'title': 'Weapons, fire and police',
     'sub': 'After physics selection',
     'badge': 'In code',
     'updated': '2026-12-17'},
    'next-assets': {'scene': 'world_next',
     'badges': [['Later', 'neutral']],
     'player': 'More expressive character animations and finer Niva bodywork and glass details.',
     'done': 'The catalog of materials and promising candidates is taking shape.',
     'now': 'Integration starts after courtyard acceptance.',
     'links': ['yard-pc', 'feel-pc'],
     'node': 'asset-finalists',
     'atlasRef': 'sp-city',
     'title': 'Material selection',
     'sub': 'Animation, bodywork and glass',
     'badge': 'Later',
     'updated': None},
}

# Each step has a short title and purpose. Expand for why, ok, no and pr.
viewer_nodes = {
    "godot": ("Original game", "We compare movement, shooting and the route through the district with the previous version."),
    "gemini": ("Game analysis", "We documented how the district works and what to preserve."),
    "doc-route": ("Player route", "From the main menu to the courtyard and a drive."),
    "doc-sys": ("System map", "We mapped how movement, combat, vehicles and sound depend on each other."),
    "doc-check": ("Test plan", "At each stage we check that the game still feels familiar."),
    "room": ("Classroom 203", "The first room lets us look around and check furniture scale."),
    "c-see": ("Room visible", "We compare desks, cabinets and aisles."),
    "c-door": ("Through the door", "The player can walk between the corridor and classroom without getting stuck."),
    "c-pc": ("PC launch", "We check the classroom in a standalone PC build."),
    "rubezh": ("First route", "The player goes from the menu to the courtyard, car and classroom."),
    "r-menu": ("Menu", "The player’s route starts here."),
    "r-niva": ("Niva by the house", "Meet the car in the courtyard."),
    "r-yard": ("Courtyard", "The open space connects the school to the road."),
    "r-203": ("Entering the classroom", "The familiar classroom is within reach of the courtyard."),
    "r-first": ("First launch", "We check that the whole route works together."),
    "w-exp": ("District transfer", "We preserve the layout of familiar streets and buildings."),
    "w-imp": ("Rebuilding the district", "We rebuild the streets from the transferred data."),
    "w-dist": ("Residential buildings", "The size and position of the buildings shape the courtyards."),
    "w-assets": ("Preparing objects", "We gather materials and models for the streets."),
    "w-env": ("Surroundings", "We fill empty areas with familiar details."),
    "w-school": ("School interior", "Furniture should leave clear aisles between rows."),
    "tavda-atlas": ("Tavda map", "We compare the district layout with real streets."),
    "l-sky": ("Time of day", "Sky color and shadow length change throughout the day."),
    "l-shade": ("Materials", "Surfaces should reflect light differently."),
    "l-rp": ("Daylight", "Ambient light makes the courtyard and facades easy to see."),
    "l-beam": ("Light rays", "Sunbeams give the air depth."),
    "f-proj": ("Combined game", "All scenes should run together."),
    "f-contracts": ("System connections", "Controls, sound and movement should work together."),
    "f-ci": ("Automated checks", "After each change we check that the game still starts."),
    "f-lic": ("Trial run", "We check that we can repeat the build."),
    "f-status": ("Project status", "The summary shows which parts are ready to test."),
    "f-parity": ("Version comparison", "We compare the same actions in the old and new games."),
    "win64-259": ("Windows game", "We prepare a version for the owner’s PC."),
    "atlas-live-tools": ("Journal and teams", "See who is testing what and which decisions are pending."),
    "onboarding-246": ("New contributor", "New contributors should be able to find their part of the game quickly."),
    "c-player": ("Player and camera", "Head turns and steps should feel natural."),
    "c-state": ("Menus and settings", "The player chooses a chapter and changes settings."),
    "c-input": ("Controls and pause", "We test the keyboard, mouse and return from pause."),
    "c-ball": ("Bullet flight", "The bullet’s path and point of impact determine damage."),
    "c-hud": ("Prompts and subtitles", "Key actions and dialogue should be easy to read on screen."),
    "c-fps": ("Camera rules", "We check eye height, speed and scale in first person."),
    "checkpoint-141": ("Checkpoint", "Restarting restores the player’s position and view direction."),
    "camera-215": ("Returning to the game", "The camera should stay steady when switching windows."),
    "wp-key": ("Arsenal", "Every weapon from pistol to grenade launcher behaves differently."),
    "wp-body": ("Body and hands", "Hand positions should match the grip on the weapon."),
    "wp-adapt": ("Shooting and aim", "Shots should match the sights and on-screen indicators."),
    "a-bodies": ("Fall and recovery", "After losing balance, the character reacts to the ground and tries to stand up."),
    "a-ai": ("Human behavior", "Crowds and police react differently to danger."),
    "a-models": ("Pedestrian movement", "A person’s walk and gestures reveal their intentions."),
    "a-crowd": ("People on the street", "We test how several people behave at once."),
    "a-joints": ("Joint movement", "Arms should bend naturally and hold a guard."),
    "a-reaction": ("Impact response", "The fighter’s movement should show where the blow landed."),
    "a-nav": ("Finding a route", "People should walk around walls and find doors."),
    "s-arch": ("Sounds around the player", "We check where footsteps, voices and the engine sound come from."),
    "s-car": ("Vehicle sound", "The car and helicopter sound different at a distance."),
    "s-wx": ("Weather and footsteps", "The surface underfoot and the weather change how the street sounds."),
    "s-player": ("Player sounds", "Sounds should match movement."),
    "s-yar": ("Yarik’s voice", "The owner records the main character’s voice. Subtitles show the lines."),
    "steps-140": ("Steps on three surfaces", "Footsteps fade when you stop and sound different on each surface."),
    "d-key": ("School walls", "The wall breaks in stages depending on the force of the impact."),
    "d-fire": ("Fire and smoke", "We check how fire spreads and smoke builds up."),
    "d-doors": ("Doors and hatch", "The force of the impact determines whether a passage opens."),
    "d-fx": ("Debris and explosions", "Smoke and flying debris show the force of the blast."),
    "p-key": ("Object durability", "Different materials withstand impacts differently."),
    "p-cloth": ("Classroom curtain", "The fabric should move when touched."),
    "p-pen": ("Penetration and ricochet", "A bullet can pierce a surface or change direction."),
    "props-115": ("Window and objects", "We test broken glass, moving the crate and resetting objects."),
    "t-key": ("Driving the Niva", "Visibility, steering response and stability in turns matter behind the wheel."),
    "t-dmg": ("Car damage", "Collisions leave dents and cracks in the glass."),
    "t-pol": ("Patrol car and helicopter", "Vehicles help the police move around the district."),
    "t-vis": ("Vehicle appearance", "We inspect the bodywork and windows up close."),
    "asset-finalists": ("Material selection", "After courtyard acceptance we’ll compare models and animations."),
    "st-key": ("Starting the game", "The prologue and introduction are still possible openings for the story."),
    "st-free": ("Free entry", "The player can explore the district without mandatory events."),
    "st-tl": ("Story scenes", "The planned scenes tie actions to dialogue."),
    "st-yar": ("Yarik’s actions", "Yarik is the proposed squad leader. His dialogue is still a draft."),
    "st-ep": ("Earlier episode", "An earlier script survives. No decision yet on continuing it."),
    "demo-f1": ("Courtyard and Niva", "We check how walking and driving work together."),
    "demo-b": ("Courtyard walk", "A separate area for testing the route on foot."),
    "demo-c": ("Niva drive", "A separate test of handling and visibility from the driver’s seat."),
    "demo-d1": ("Pistol in hand", "We check the grip and hand positions."),
    "demo-d2": ("Fighter and window", "We check how the fighter and glass respond to a hit."),
    "demo-e": ("Courtyard sound", "We listen to the surroundings and player actions together."),
    "demo-f2": ("Combined test", "We repeat the entire route in one version of the game."),
    "hz-m0": ("Reliable startup", "The game must start reliably before we test the courtyard."),
    "hz-m1": ("Courtyard and school", "The route leads through the school, back into the courtyard and to the exit."),
    "hz-m2": ("People and objects", "In the school you can walk between people and move a crate."),
    "hz-m3": ("Bodywork and glass", "We compare light and heavy collision damage."),
    "hz-m4": ("Courtyard acceptance", "The owner needs to complete the whole route twice on Windows."),
    "bugs-196": ("Repeat drive", "We test fixes to visibility and vehicle stability."),
    "w11-frame": ("Smooth movement", "We look for delays during the walk and collisions."),
    "i13-capture": ("Niva impact", "The impact and fall should be visible from both sides of the road."),
    "i13-matrices": ("Angled impact", "We compare leg positions when the bumper makes contact from the left and right."),
    "i13-input": ("Shooting and controls", "We check whether you can aim immediately after restarting."),
    "i13-report": ("Engine choice", "The owner makes the final decision after running the game on Windows."),
}
for item in N:
    if item["id"] in viewer_nodes:
        item["viewer"] = viewer_nodes[item["id"]]
    # The work graph places I-13 tasks under People. The viewer groups them with the physics choice.
    if item["id"] in ("a-reaction", "a-joints", "a-bodies") or item["id"].startswith("i13-"):
        item["viewerFamily"] = "phys"

decision["hubs"] = {
    "src": ("Original", "plan-root"),
    "gem": ("Analysis", "plan-root"),
    "k203": ("Classroom 203", "yard-school"),
    "rub": ("First milestone", "plan-root"),
    "demo": ("Courtyard and Niva", "yard-overview"),
    "hz": ("Full district", "next-assets"),
    "world": ("World and Tavda", "next-district"),
    "light": ("Light and sky", "next-district"),
    "fnd": ("Core and builds", "plan-root"),
    "core": ("Player and core", "feel-overview"),
    "wpn": ("Weapons", "next-combat"),
    "act": ("People and AI", "yard-niva"),
    "snd": ("Sound and feel", "feel-overview"),
    "dest": ("Destruction and fire", "next-combat"),
    "phys": ("Character physics", "phys-overview"),
    "tech": ("Vehicles and Niva", "yard-niva"),
    "story": ("Story and Yarik", "plan-root"),
}

viewer_families = {
    "src": "We keep the original to compare each part of the new game against it.",
    "gem": "We broke the player’s route into actions and listed the checks.",
    "k203": "The first room sets the scale of doors, furniture and the player.",
    "rub": "The first continuous route from the menu to the courtyard, car and classroom.",
    "demo": "One courtyard brings together a pedestrian, a car and people inside the school.",
    "hz": "We test the whole route on the owner’s PC before expanding to the larger district.",
    "world": "Tavda’s streets, courtyards and buildings form the future district.",
    "light": "The time of day affects how clearly you see houses, streets and people’s silhouettes.",
    "fnd": "The shared project lets us repeat checks and build the game for PC.",
    "core": "First-person view, movement and returning from pause.",
    "wpn": "Weapons should differ in grip, recoil and the effect of each shot.",
    "act": "Pedestrians and police notice nearby events and choose routes through the district.",
    "snd": "Footsteps reveal the surface underfoot. You can locate the car by sound.",
    "dest": "We check how impacts, explosions and fires change the school and courtyard.",
    "phys": "We compare fighters’ reactions and how objects behave in collisions.",
    "tech": "Driving, damage and the vehicles due after courtyard testing.",
    "story": "Free exploration is separate from early versions of Yarik’s story.",
}
for family in families:
    family["viewer"] = viewer_families[family["id"]]

viewer_results = {
    "godot": ("We preserved the original «Перекличка» as a separate version.",
              "We can return to it to compare scenes and game behavior."),
    "gemini": ("We analyzed the original game and prepared three guides.",
               "They document the route, connections between systems and order of checks."),
    "doc-route": ("We traced the player’s route through the original scenes.",
                  "The description lets us check the order of scenes and transitions."),
    "doc-sys": ("We documented the original game’s systems and how they connect.",
                "The guide helps trace how parts of the game affect each other."),
    "doc-check": ("We listed the tasks for the port and put them in order.",
                  "The list preserves the original plan for tracking progress."),
    "room": ("The owner accepted the standalone build of classroom 203 and the corridor.",
             "Sound, smoothness and how characters sit at desks still need testing in this scene."),
    "c-see": ("We built the classroom and compared two views with the original game.",
              "The room appears in the accepted build. Lighting differs from the original."),
    "c-door": ("We moved furniture apart near the cabinets to clear the aisle.",
               "We confirmed that you can walk through the classroom door in the accepted build."),
    "c-pc": ("We built and ran the classroom and corridor on the owner’s PC.",
             "Text no longer shows through surfaces in this build."),
    "rubezh": ("We completed the trial route from the menu to classroom 203 on Windows.",
               "Repeat after the curtain shadow fix. The full route, sound and smoothness still need testing."),
    "r-menu": ("We tested starting a new game, pausing and loading a save in the trial build.",
               "From the menu you can resume at either of two saved points."),
    "r-niva": ("We tested the ride, skipping it, parking and getting out on the trial route.",
               "When the car stops, the trunk opens and the player takes control in the courtyard."),
    "r-yard": ("We walked from the drop-off point to the entrance of Block A on the trial route.",
               "Loading the courtyard save lets you continue on foot toward the building."),
    "r-203": ("We reached the classroom directly and via classroom 103 on the trial route.",
              "Both routes end just inside classroom 203, where a completion marker appears."),
    "r-first": ("The owner launched a clean project on Windows and tested the mouse on the pistol range.",
                "First launch results are in. The full courtyard route has a separate test."),
    "f-proj": ("We built the shared project and the owner ran the courtyard and Niva scene on Windows.",
               "This scene tests the courtyard, school and car together."),
    "f-contracts": ("We set common rules for hits, targets and surfaces and tested them separately.",
                    "Some game systems already use these rules. We still need to test them together in the scene."),
    "f-ci": ("An automated run prepared both versions of the project and built them for Windows.",
              "New builds can go through the same checks before a manual launch."),
    "f-lic": ("The trial run passed 99 automated checks and produced a Windows build.",
               "This build passed 30 route checkpoints in a test environment. A live PC run is separate."),
    "f-status": ("We compared the port summary with the board and checked 52 cards.",
                  "The summary shows what has moved over and what still needs testing."),
    "f-parity": ("Two runs of the original game produced identical data at 17 comparison points.",
                  "Capture the same places in the new Windows version and compare the frames and smoothness."),
    "atlas-live-tools": ("We published the primary and backup Atlas and checked status updates.",
                         "The team list shows who leads each task, what changed hands and which packages arrived."),
    "w-exp": ("We exported building shapes, materials, lighting and layouts for the district and school.",
               "The two exports matched. We can now use them to build the district in the new version."),
    "w-imp": ("We prepared to rebuild the district and school from the export and matched 30 materials.",
               "Open the full scene on PC and check it and its materials."),
    "w-assets": ("We prepared models, textures and animations for transfer and tested file processing.",
                  "Check model import and the direction of movement in the new game."),
    "w-env": ("We assembled and checked 41 models for the school, courtyards, housing and stadium.",
              "Place the models in the working scenes and check scale, lighting and walkways."),
    "l-sky": ("We checked sky and lighting calculations at 12 times from day to evening.",
              "Watch the lighting change and inspect the sky in the game scene."),
    "l-shade": ("We mapped all 15 original material types to equivalents in the new version.",
                "Check how the materials look under lighting and how they affect smoothness in the game."),
    "l-rp": ("We confirmed four frames of the daylight courtyard trial and a clean Windows launch.",
             "Compare the shared scene’s appearance and smoothness on the owner’s PC."),
    "l-beam": ("We transferred and checked the settings for drawing light rays.",
               "Check how the rays look in motion and how they affect smoothness."),
    "c-ball": ("Bullet paths matched the original game in separate tests.",
               "Check hits on surfaces, marks, sparks and sound in the game scene."),
    "c-fps": ("We closed 20 of 21 first-person gameplay checks. The healing decision is on hold.",
              "Assess controls, visibility and smoothness in the PC game."),
    "checkpoint-141": ("The owner confirmed that restarting restored the exact position and view direction.",
                       "On the test range this checkpoint stays separate from other saves."),
    "camera-215": ("We fixed the camera jump when returning to the game window.",
                   "The owner confirmed on Windows that the camera stays put when mouse control returns."),
    "wp-body": ("We still need to transfer the player’s body and hands.",
                "Their first-person appearance and movement remain untested in the new version."),
    "wp-adapt": ("We prepared shooting rules separately. Connections to controls and the display are pending.",
                 "Test the sights, hand movements, flashes and sound together in the game."),
    "a-ai": ("Police and crowd behavior rules matched the original game in three tests.",
             "Check how characters act and find their way inside the school."),
    "a-models": ("We listed pedestrian movements and checked a seated character’s pose.",
                 "Test motion on the game models and check how smoothly crowded scenes run."),
    "a-crowd": ("The crowd rules are in place. We still need to place people in the scene.",
                "Connect character positions and movements and test them in the game."),
    "a-nav": ("We prepared route data for the district and school. Two exports matched.",
              "Check actual passages and whether people can find detours after damage."),
    "s-arch": ("We checked the sound mixing rules against the original game.",
               "Listen to how the sounds blend in the game."),
    "s-wx": ("We prepared 12 sounds for wood, glass and gravel and checked the rain settings.",
             "Listen to rain and footsteps together in the new PC version."),
    "s-yar": ("We left space for Yarik’s voice and kept the subtitles.",
              "The owner still needs to record the lines."),
    "d-key": ("Separate tests passed for breaking walls and glass and creating debris.",
              "Check flying debris and smoothness as the school breaks apart in the game."),
    "d-fire": ("In two tests the fire spread in the original order and the amount of smoke matched.",
               "Check how fire and smoke look in the classroom and how they affect smoothness."),
    "d-doors": ("We tested door and hatch interactions separately.",
                "Check how doors block passages and respond to damage in the game."),
    "d-fx": ("We checked the settings for blast debris, flashes and shaking.",
             "Assess smoke, scorch marks and how smoothly these effects run in the game scene."),
    "p-key": ("We recorded the agreed stages of wall and glass damage and prepared furniture data.",
              "Prepare the fragments and test how objects break in the game."),
    "p-cloth": ("We checked the properties of the sheer curtain for the first trial in classroom 203.",
                "Choose a cloth simulation method and test curtain movement and contact with objects."),
    "p-pen": ("Bullet penetration and ricochets on game surfaces are still ahead.",
              "Set the material responses and check them in the scene."),
    "t-pol": ("Patrol car and helicopter movement rules passed separate tests.",
              "Test routes, collisions, appearance and sound in the game."),
    "t-vis": ("Vehicle visuals and replacement models are still ahead.",
              "We have yet to see how the new models look in the game."),
    "st-key": ("We checked the prologue scene order and dialogue against the original game.",
               "The lines are still drafts. Watch the introduction with its cameras in the game."),
    "st-free": ("We checked the sequence of the Niva’s arrival, trunk opening and handover of control.",
                "Connect the introduction to the shared scene’s cameras and test on Windows."),
    "st-tl": ("We tested the rules for the planned story scenes separately.",
              "We still need to connect controls, text and sound in the game."),
    "st-yar": ("We compared Yarik’s sequence of actions as commander with the original game.",
               "Transfer his model and weapon handling and test them in the game."),
    "c-player": ("We tested stairs, movement and returning to play.", "Assess visibility and speed on the owner’s PC."),
    "c-state": ("Pause and settings work in the shared scene.", "Check menu usability by hand."),
    "c-input": ("We tested pausing on foot and behind the wheel.", "The Russian keyboard layout and cursor still need Windows checks."),
    "w-school": ("We tested entering the school and returning to the courtyard.", "Inspect the rooms and passages in person."),
    "t-key": ("We tested acceleration, braking and body roll in turns.", "Assess the car’s weight and steering response on PC."),
    "t-dmg": ("Glass takes damage in two stages. Reset clears the damage.", "Repeat the collisions on Windows."),
    "st-ep": ("We kept an early version of the story.", "The owner decides whether to bring the episode back."),
    "demo-c": ("We tested launching a standalone drive.", "Judge steering, camera and the feel of the car’s weight in the shared courtyard."),
    "demo-d1": ("We adjusted the pistol’s position in the hands.", "Inspect the grip and reload on Windows."),
    "demo-d2": ("We tested hits in the shared courtyard.", "We saw a jerk when the fighter got up. Repeat on PC."),
    "demo-e": ("The courtyard and car sounds loaded.", "Listen to footsteps and the engine with headphones."),
    "demo-f2": ("The owner launched the first combined build.", "Repeat the recovery after a fall."),
    "hz-m0": ("We checked that the fighter returned to position after being displaced.", "Reproduce the jerk the owner saw."),
    "hz-m3": ("Repeated impacts cause cumulative damage.", "Check the camera and stability after collisions."),
    "props-115": ("We tested the window and resetting the crate.", "Assess how the objects look in the shared scene."),
    "bugs-196": ("We changed the camera, vehicle stability and how people behave.", "Repeat the drive on the owner’s PC."),
    "win64-259": ("Automated checks passed.", "Changes to how we release builds have yet to reach the main version."),
    "onboarding-246": ("We updated the launch instructions.", "Add the link to the contributor guide."),
    "tavda-atlas": ("We tested the first section on PC.", "Terrain and street views are still under review on the Tavda map."),
    "i13-matrices": ("We reproduced two sets of vehicle impacts.", "Compare leg positions at impact in both engines."),
}
for item in N:
    if item["id"] in viewer_results:
        item["summary"] = viewer_results[item["id"]]

decision["progress"] = {
    "done": ["This step passed its check.", "This step is in place. Its connections to the rest of the game appear below."],
    "active": ["We have a preliminary result.", "Check behavior in the full game."],
    "owner": ["A PC test is ready.", "We need the owner’s manual test result."],
    "code": ["The project already includes the logic.", "Confirm that it works in the game scene."],
    "future": ["This step is on the plan.", "No confirmed result yet."],
}


DATA = {
 "title": "Kvartal 01 · Atlas",
 "subtitle": "The move to Unity · progress and verified results",
 "route": ["godot", "gemini", "room", "rubezh", "demo-f1", "demo-f2", "hz-m0"],
 "developmentPlan": {"decision": decision, "acceptance": "hz-m4", "work": work, "branches": branches},
 "statuses": statuses, "families": families, "nodes": N,
 "kicker": "Development journal · December 2026",
 "asof": "22 December 2026 · 95bd95b",
 "footer": "Godot → Unity",
}
