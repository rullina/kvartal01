/* Offline desktop Chromium checks. Pass the control HTML, Runs and a scratch directory. */
"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const { spawnSync } = require("node:child_process");
const { chromium } = require("playwright");

const recorded = process.argv[2] === "--recorded";
const [report, runs, scratch] = process.argv.slice(recorded ? 3 : 2).map(value => path.resolve(value));
assert(report && runs && (recorded || scratch),
  "verify.cjs REPORT.html RUNS EMPTY_SCRATCH | verify.cjs --recorded REPORT.html RUNS");

function generate(input, output, revision, expectedStatus = 0, extra = []) {
  const proc = spawnSync("python3", [path.join(__dirname, "report.py"), input, output,
    "--revision", revision, "--source", "Browser test fixture", ...extra], {encoding: "utf-8"});
  assert.equal(proc.status, expectedStatus, proc.stderr);
  return proc.stderr;
}

async function visible(locator) {
  await locator.waitFor({state: "visible"});
}

async function value(page, name) {
  return page.locator(name).textContent();
}

async function open(page, file) {
  await page.setContent(fs.readFileSync(file, "utf-8"));
  await visible(page.locator("#position"));
}

async function control(browser, file) {
  const context = await browser.newContext({offline: true, viewport: {width: 1440, height: 1050}});
  const page = await context.newPage();
  const problems = [];
  page.on("pageerror", error => problems.push(error.message));
  page.on("request", request => {
    if (/^https?:/.test(request.url())) problems.push(request.url());
  });

  await open(page, file);
  const payload = await page.locator("#report-data").textContent().then(JSON.parse);
  assert.equal(payload.pairs.length, 42);
  assert.equal(payload.logs.pairs, 84);
  assert.match(await value(page, "#availability"), /No frames.*exchange recording missing.*carStudy data missing/);
  assert.match(await value(page, "#lane-a .placeholder"), /Gap/);
  assert.match(await value(page, "#lane-b .placeholder"), /Gap/);
  assert.match(await value(page, "#lane-a .frame"), /Step 0 · frame 1/);

  await page.locator("#next").click();
  assert.match(await value(page, "#lane-b .frame"), /Step 1 · frame 2/);
  await page.locator("#prev").click();
  assert.equal(await page.locator("#timeline").inputValue(), "0");
  const aContact = payload.pairs[0].lanes.A.contact;
  const bContact = payload.pairs[0].lanes.B.contact;
  assert.notEqual(aContact, bContact, "Control data must exercise different anchors");
  await page.locator("#jump").click();
  assert.equal(await page.locator("#timeline").inputValue(), String(Math.min(aContact, bContact)));

  await page.locator("#sync").selectOption("contact");
  assert.equal(await page.locator("#timeline").inputValue(), "0");
  assert.match(await value(page, "#lane-a .frame"), new RegExp("Step " + aContact));
  assert.match(await value(page, "#lane-b .frame"), new RegExp("Step " + bContact));
  await page.locator("#start").click();
  assert.equal(Number(await page.locator("#timeline").inputValue()), -Math.max(aContact, bContact));
  assert.equal((await page.locator(".placeholder").allTextContents()).filter(t => /Outside track range/.test(t)).length, 1);
  await page.locator("#end").click();
  assert.equal(Number(await page.locator("#timeline").inputValue()), 269 - Math.min(aContact, bContact));

  const miss = payload.pairs.findIndex(p => p.case === "miss" && p.pair === 1);
  await page.locator("#case").selectOption(String(miss));
  await page.locator("#jump").click();
  assert.equal(await page.locator("#timeline").inputValue(), "0");
  assert.match(await value(page, "#lane-a .frame"), new RegExp("Step " + payload.pairs[miss].lanes.A.action));

  await page.locator("#speed").selectOption("2");
  await page.locator("#play").click();
  await page.waitForFunction(() => Number(document.querySelector("#timeline").value) >= 3);
  await page.locator("#play").click();
  assert.equal(await value(page, "#play"), "Play");
  await page.locator("#angle").selectOption("oblique");

  const downloadEvent = page.waitForEvent("download");
  await page.getByRole("button", {name: /pairs\.csv/}).click();
  const download = await downloadEvent;
  assert.equal(download.suggestedFilename(), "pairs.csv");
  assert.deepEqual(fs.readFileSync(await download.path()), fs.readFileSync(path.join(runs, "pairs.csv")));
  assert.deepEqual(problems, []);

  const pictures = await page.evaluate(() => {
    const canvas = Object.assign(document.createElement("canvas"), {width: 32, height: 18});
    const ctx = canvas.getContext("2d");
    return ["#e2a856", "#6fc7de"].map(color => {
      ctx.fillStyle = color;
      ctx.fillRect(0, 0, canvas.width, canvas.height);
      return canvas.toDataURL("image/jpeg").split(",")[1];
    });
  });
  await page.screenshot({path: path.join(scratch, "control.png"), fullPage: true});
  await context.close();
  return {payload, pictures};
}

function makeFixture(payload, pictures, directory) {
  fs.mkdirSync(directory);
  fs.copyFileSync(path.join(runs, "pairs.csv"), path.join(directory, "pairs.csv"));
  fs.copyFileSync(path.join(runs, "pairs.log"), path.join(directory, "pairs.log"));
  const manifests = [];
  for (const [engine, lane] of Object.entries(payload.pairs[0].lanes)) {
    const index = engine === "A" ? 0 : 1;
    const folder = path.join(directory, "film", "pairs", "clean", "p1-s1301", engine);
    fs.mkdirSync(folder, {recursive: true});
    function writeSample(step, last, skip) {
      const frame = step + 1;
      const files = ["side", "oblique"].map((angle, number) => {
        if (angle === skip) return "";
        const file = angle + "-" + String(frame).padStart(4, "0") + ".jpg";
        fs.writeFileSync(path.join(folder, file), Buffer.from(pictures[(index + number) % 2], "base64"));
        return file;
      });
      return [payload.revision, frame, step, last, ...files].join(",");
    }
    const manifest = path.join(folder, "capture.csv");
    fs.writeFileSync(manifest, [
      "revision,frame,step,last,side,oblique",
      writeSample(0, 0),
      writeSample(lane.contact, 0, engine === "B" ? "oblique" : ""),
      writeSample(lane.end, 1),
    ].join("\n"));
    manifests.push(manifest);
  }

  const [header, ...lines] = fs.readFileSync(path.join(runs, "pairs.csv"), "utf-8").trim().split("\n");
  const cars = lines.find(line => line.startsWith("Open Delirium++,") && line.includes(",direct80,1,"));
  fs.writeFileSync(path.join(directory, "cars.csv"), header + ",variant\n" + cars + ",moving\n");
  fs.writeFileSync(path.join(directory, "segments.csv"), [
    "case,engine,variant,frame,sub,steps,hip_changed,slot,part,box,display_m,raw_m,flags_sdk,car_z,hip_z",
    "direct80,Open Delirium++,moving,724,1,4,False,0,0,0,0.99,0.98,0,0,0",
    "direct80,Open Delirium++,moving,724,4,4,True,17,19,1,0.12,0.03,0,0,0",
    "direct80,Open Delirium++,moving,724,4,4,True,16,20,1,0.04,0.08,0,0,0",
  ].join("\n"));
  return manifests;
}

async function fixture(browser, {payload, pictures}) {
  const directory = path.join(scratch, "fixture");
  const html = path.join(scratch, "fixture.html");
  assert.match(generate(runs, html, payload.revision, 1, ["--require-complete"]), /exchange/);
  const manifests = makeFixture(payload, pictures, directory);
  generate(directory, html, payload.revision);
  const page = await browser.newPage({offline: true, viewport: {width: 1440, height: 1050}});

  await open(page, html);
  await visible(page.locator("#lane-a img"));
  await visible(page.locator("#lane-b img"));
  assert.notEqual(await page.locator("#lane-a img").getAttribute("src"), await page.locator("#lane-b img").getAttribute("src"));
  await page.locator("#next").click();
  assert(await page.locator("#lane-a img").isHidden());
  assert.match(await value(page, "#lane-a .placeholder"), /between scheduled/);

  await page.locator("#sync").selectOption("contact");
  await visible(page.locator("#lane-a img"));
  await visible(page.locator("#lane-b img"));
  await page.locator("#angle").selectOption("oblique");
  await visible(page.locator("#lane-a img"));
  assert(await page.locator("#lane-b img").isHidden());
  assert.match(await value(page, "#lane-b .placeholder"), /Gap/);

  const car = payload.pairs.findIndex(p => p.case === "direct80" && p.pair === 1);
  await page.locator("#case").selectOption(String(car));
  const study = await value(page, "#study-body");
  assert.match(study, /12 cm · step 724\/4 · slot 17/);
  assert.match(study, /8 cm · step 724\/4 · part 20/);
  assert.doesNotMatch(study, /99 cm|98 cm/);
  await page.close();

  const manifest = manifests[0];
  const original = fs.readFileSync(manifest, "utf-8");
  fs.writeFileSync(manifest, original.replace(payload.revision, "0".repeat(40)));
  assert.match(generate(directory, html, payload.revision, 1), /frame revision/);
  fs.writeFileSync(manifest, original);
  fs.appendFileSync(path.join(directory, "pairs.log"), "\nI13 ARSA,bad\n");
  assert.match(generate(directory, html, payload.revision, 1), /differ from CSV/);
  fs.copyFileSync(path.join(runs, "pairs.log"), path.join(directory, "pairs.log"));
}

async function recordedReport(browser) {
  const page = await browser.newPage({offline: true, viewport: {width: 1440, height: 1050}});
  const errors = [];
  page.on("pageerror", error => errors.push(error.message));
  await open(page, report);
  const payload = await page.locator("#report-data").textContent().then(JSON.parse);
  assert.deepEqual(payload.logs, {pairs: 84, exchange: 2, cars: 24});
  const cases = ["clean", "counter", "free", "series", "miss", "direct80", "edge80", "direct30", "pass"];
  for (const caseName of cases) {
    const index = payload.pairs.findIndex(pair => pair.case === caseName && pair.seed === 1301);
    assert(index >= 0, caseName);
    const {A, B} = payload.pairs[index].lanes;
    await page.locator("#case").selectOption(String(index));
    await page.locator("#sync").selectOption("input");
    // Exchange starts recording at frame 5. Other takes also show frame 1.
    const start = Math.max(A.scheduled[0], B.scheduled[0]);
    for (const angle of ["side", "oblique"]) {
      await page.locator("#angle").selectOption(angle);
      await page.locator("#timeline").fill(String(start));
      await visible(page.locator("#lane-a img"));
      await visible(page.locator("#lane-b img"));
      assert.equal(A.counts[angle], A.scheduled.length, caseName);
      assert.equal(B.counts[angle], B.scheduled.length, caseName);
    }
    await page.locator("#end").click();
    assert.equal(Number(await page.locator("#timeline").inputValue()), Math.max(A.end, B.end));
    if (A.end === B.end) {
      await visible(page.locator("#lane-a img"));
      await visible(page.locator("#lane-b img"));
    }
  }
  const downloadEvent = page.waitForEvent("download");
  await page.getByRole("button", {name: /segments\.csv/}).click();
  const download = await downloadEvent;
  assert.deepEqual(fs.readFileSync(await download.path()), fs.readFileSync(path.join(runs, "segments.csv")));
  assert.deepEqual(errors, []);
  await page.close();
  console.log("Chromium offline: both tracks and views in nine recordings, ranges and CSV.");
}

(async () => {
  if (!recorded) fs.mkdirSync(scratch, {recursive: true});
  const browser = await chromium.launch({
    executablePath: process.env.CHROMIUM || undefined,
    args: ["--no-sandbox"],
  });
  try {
    if (recorded) await recordedReport(browser);
    else {
      const sample = await control(browser, report);
      await fixture(browser, sample);
      console.log("Chromium offline: A/B, both sync modes and views, stepping, playback, range, CSV, gaps and D2/LEAD peaks.");
    }
  } finally {
    await browser.close();
  }
})().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
