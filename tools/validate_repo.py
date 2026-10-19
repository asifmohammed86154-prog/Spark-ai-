#!/usr/bin/env python3
"""
Spark repository validator.

    python3 tools/validate_repo.py

This is the check that runs on every change. It cannot compile C# (that needs the .NET SDK), but it
does verify the things that are easy to get wrong and expensive to discover later:

  * every .csproj parses, and no project takes a NuGet dependency (ADR-002: the engine must build
    from a clean clone with only the SDK)
  * Spark.sln lists exactly the projects on disk, and every ProjectReference target exists
  * engine-data/quality-tiers.json satisfies the same invariants QualityTable.Validate enforces at
    runtime, and its tier names still match the QualityTier enum in the C# source
  * every component "type" named in a scene file resolves to a real class
  * every C# file has balanced delimiters and its namespace matches its folder
  * every relative Markdown link in the docs resolves

Exit code 0 means everything passed.
"""

from __future__ import annotations

import json
import re
import shutil
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent

FAILURES: list[str] = []
CHECKS = 0


def check(condition: bool, message: str) -> bool:
    global CHECKS
    CHECKS += 1
    if not condition:
        FAILURES.append(message)
    return condition


def section(title: str) -> None:
    print(f"\n{title}")
    print("-" * len(title))


# --------------------------------------------------------------------- projects

CSPROJ_GLOB = ("src/*/*.csproj", "tests/*/*.csproj")


def find_projects() -> list[Path]:
    found: list[Path] = []
    for pattern in CSPROJ_GLOB:
        found.extend(sorted(ROOT.glob(pattern)))
    return found


def validate_projects() -> list[Path]:
    section("Projects")

    props = ROOT / "Directory.Build.props"
    if not check(props.is_file(), "Directory.Build.props is missing"):
        return []

    try:
        props_root = ET.parse(props).getroot()
        tfm = props_root.findtext("./PropertyGroup/TargetFramework")
        check(tfm is not None, "Directory.Build.props does not set TargetFramework")
        print(f"  TargetFramework : {tfm}")
    except ET.ParseError as exc:
        check(False, f"Directory.Build.props is not valid XML: {exc}")
        return []

    projects = find_projects()
    check(len(projects) >= 7, f"expected at least 7 projects, found {len(projects)}")

    for csproj in projects:
        rel = csproj.relative_to(ROOT)
        try:
            root = ET.parse(csproj).getroot()
        except ET.ParseError as exc:
            check(False, f"{rel} is not valid XML: {exc}")
            continue

        ns = {"msbuild": "http://schemas.microsoft.com/developer/msbuild/2003"}
        # SDK-style projects have no namespace on PropertyGroup/ItemGroup.
        packages = root.findall(".//PackageReference")
        check(len(packages) == 0,
              f"{rel} declares {len(packages)} PackageReference(s); the engine must build offline (ADR-002)")

        for reference in root.findall(".//ProjectReference"):
            include = reference.get("Include", "")
            target = (csproj.parent / include.replace("\\", "/")).resolve()
            check(target.is_file(), f"{rel} references a missing project: {include}")
            print(f"  {rel.parts[-2]:<20} -> {Path(include).name}")

    return projects


# --------------------------------------------------------------------- solution

def validate_solution(projects: list[Path]) -> None:
    section("Solution")

    sln = ROOT / "Spark.sln"
    if not check(sln.is_file(), "Spark.sln is missing"):
        return

    text = sln.read_text(encoding="utf-8-sig")
    listed = dict(re.findall(r'Project\("\{[0-9A-Fa-f-]+\}"\)\s*=\s*"([^"]+)",\s*"([^"]+)"', text))

    check(len(listed) == len(projects),
          f"Spark.sln lists {len(listed)} projects but {len(projects)} exist on disk")

    for name, path in listed.items():
        resolved = (ROOT / path.replace("\\", "/")).resolve()
        check(resolved.is_file(), f"Spark.sln references a missing file: {path}")

    on_disk = {p.resolve() for p in projects}
    in_sln = {(ROOT / p.replace("\\", "/")).resolve() for p in listed.values()}

    for missing in sorted(on_disk - in_sln):
        check(False, f"{missing.relative_to(ROOT)} is not in Spark.sln")
    for extra in sorted(in_sln - on_disk):
        check(False, f"Spark.sln lists {extra} which is not a project on disk")

    print(f"  {len(listed)} projects listed, all resolve")


# --------------------------------------------------------------------- quality table

TIER_ORDER = ["Minimal", "Low", "Medium", "High", "Ultra"]


def validate_quality_table() -> None:
    section("Quality table (the adaptive-graphics data)")

    path = ROOT / "engine-data" / "quality-tiers.json"
    if not check(path.is_file(), "engine-data/quality-tiers.json is missing"):
        return

    data = json.loads(path.read_text(encoding="utf-8"))

    tiers = data["tiers"]
    names = [t["name"] for t in tiers]
    check(names == TIER_ORDER, f"tiers must be {TIER_ORDER}, got {names}")

    # The JSON and the C# enum must agree, or classification silently picks the wrong row.
    enum_source = ROOT / "src" / "Spark.Rendering" / "QualityTier.cs"
    if enum_source.is_file():
        body = enum_source.read_text(encoding="utf-8")
        match = re.search(r"enum\s+QualityTier\s*\{(.*?)\}", body, re.S)
        if check(match is not None, "could not find the QualityTier enum in QualityTier.cs"):
            members = re.findall(r"(\w+)\s*=\s*(\d+)", match.group(1))
            enum_names = [name for name, _ in members]
            enum_values = [int(value) for _, value in members]
            check(enum_names == TIER_ORDER, f"QualityTier enum is {enum_names}, table is {names}")
            check(enum_values == list(range(len(TIER_ORDER))),
                  f"QualityTier values must be 0..{len(TIER_ORDER) - 1}, got {enum_values}")
            print(f"  enum agrees with the table: {', '.join(enum_names)}")

    for index, tier in enumerate(tiers):
        name = tier["name"]
        check(0.25 <= tier["renderScale"] <= 2.0, f"{name}: renderScale {tier['renderScale']} outside [0.25, 2.0]")
        check(tier["maxVisibleLights"] >= 1, f"{name}: must allow at least one light")
        check(tier["particleBudget"] >= 0, f"{name}: particleBudget cannot be negative")
        check(15 <= tier["targetFrameRate"] <= 360, f"{name}: targetFrameRate {tier['targetFrameRate']} implausible")
        check(tier["maxPixelCount"] >= 65_536, f"{name}: maxPixelCount too small")
        check(tier["shadowResolution"] >= 0, f"{name}: shadowResolution negative")
        if tier["shadowsEnabled"]:
            check(tier["shadowResolution"] > 0, f"{name}: shadows enabled with a zero resolution")
        else:
            check(tier["shadowResolution"] == 0, f"{name}: shadows disabled but a resolution is set")

        if index > 0:
            previous = tiers[index - 1]
            check(tier["renderScale"] >= previous["renderScale"],
                  f"{name} renderScale {tier['renderScale']} regresses below {previous['name']} ({previous['renderScale']})")
            check(tier["targetFrameRate"] >= previous["targetFrameRate"],
                  f"{name} targetFrameRate regresses below {previous['name']}")
            check(not (previous["shadowsEnabled"] and not tier["shadowsEnabled"]),
                  f"{name} disables shadows that {previous['name']} enables")
            check(tier["particleBudget"] >= previous["particleBudget"],
                  f"{name} particleBudget regresses below {previous['name']}")
            check(tier["maxVisibleLights"] >= previous["maxVisibleLights"],
                  f"{name} maxVisibleLights regresses below {previous['name']}")

    weights = data["classification"]["weights"]
    total = sum(weights.values())
    check(abs(total - 1.0) < 1e-6, f"classification weights sum to {total}, must be 1.0")

    thresholds = data["classification"]["thresholds"]
    scores = [t["minScore"] for t in thresholds]
    check(scores == sorted(scores, reverse=True), f"thresholds must strictly descend, got {scores}")
    check(scores[-1] == 0, "the lowest threshold must be 0 so every machine gets a tier")
    reachable = {t["tier"] for t in thresholds}
    check(reachable == set(TIER_ORDER), f"unreachable tiers: {sorted(set(TIER_ORDER) - reachable)}")

    governor = data["governor"]
    check(0 < governor["smoothingAlpha"] <= 1, "smoothingAlpha must be in (0, 1]")
    check(governor["headroomRatio"] < governor["overshootRatio"],
          "headroomRatio must be below overshootRatio or quality oscillates")
    check(governor["renderScaleHardFloor"] <= governor["renderScaleFloor"],
          "renderScaleHardFloor must not exceed renderScaleFloor")
    check(governor["renderScaleHardFloor"] >= 0.1, "a hard floor below 0.1 is unreadable, not adaptive")

    gpus = data["gpuDatabase"]
    check(len(gpus) >= 10, f"gpu database has only {len(gpus)} entries")
    for gpu, score in gpus.items():
        # A non-int here is not a style problem: it makes Dictionary<string, int> throw on load.
        check(isinstance(score, int), f"gpu '{gpu}' must map to an integer, got {type(score).__name__}")
        if isinstance(score, int):
            check(0 <= score <= 100, f"gpu '{gpu}' score {score} outside [0, 100]")

    validate_json_keys("tier row", tiers[0], "QualityTierDefinition")
    for index, tier in enumerate(tiers):
        validate_json_keys(f"tier '{tier['name']}'", tier, "QualityTierDefinition")
    validate_json_keys("governor", governor, "GovernorConfig")
    validate_json_keys("weights", weights, "ClassificationWeights")
    validate_json_keys("threshold", thresholds[0], "TierThreshold")

    print(f"  {len(tiers)} tiers, {len(thresholds)} thresholds, {len(gpus)} known GPUs, weights sum {total:.2f}")

    # The csproj must really embed this file, or a built game carries no graphics policy.
    rendering = ROOT / "src" / "Spark.Rendering" / "Spark.Rendering.csproj"
    body = rendering.read_text(encoding="utf-8")
    check("quality-tiers.json" in body, "Spark.Rendering.csproj does not embed quality-tiers.json")
    check("Spark.Rendering.quality-tiers.json" in body,
          "the embedded resource must be named Spark.Rendering.quality-tiers.json (QualityTable.EmbeddedResourceName)")


def csharp_settable_properties(class_name: str) -> set[str]:
    """Names of `public X Y { get; set; }` members of a class in QualityTable.cs."""
    source = (ROOT / "src" / "Spark.Rendering" / "QualityTable.cs").read_text(encoding="utf-8")
    match = re.search(r"class\s+" + class_name + r"\b(.*?)(?=\npublic sealed class |\Z)", source, re.S)
    if match is None:
        return set()
    return set(re.findall(r"public\s+[\w<>\[\],.?]+\s+(\w+)\s*\{\s*get;\s*set;\s*\}", match.group(1)))


def camel_case(name: str) -> str:
    return name[0].lower() + name[1:]


def validate_json_keys(label: str, payload: dict, class_name: str, allowed_extra: tuple[str, ...] = ()) -> None:
    """
    System.Text.Json silently ignores properties it does not recognise, so a misspelled key in the
    quality table would not fail — it would quietly leave a setting at its default. Compare the JSON
    keys against the C# properties they must land on.
    """
    properties = {camel_case(name) for name in csharp_settable_properties(class_name)}
    if not properties:
        check(False, f"could not read the properties of {class_name} from QualityTable.cs")
        return

    for key in payload:
        if key.startswith("$") or key in allowed_extra:
            continue
        check(key in properties,
              f"{label}: JSON key '{key}' has no matching {class_name} property and would be ignored")

    print(f"  {label}: {len(payload)} keys all map to {class_name}")


# --------------------------------------------------------------------- scenes

BUILTIN_COMPONENTS = {"Camera", "Light", "MeshRenderer"}


def validate_scenes() -> None:
    section("Scene and project files")

    component_classes = set()
    for source in list((ROOT / "src").rglob("*.cs")) + list((ROOT / "samples").rglob("*.cs")):
        text = source.read_text(encoding="utf-8")
        for match in re.finditer(r"class\s+(\w+)\s*:\s*([\w.]+)", text):
            name, base = match.group(1), match.group(2)
            if base.split(".")[-1] == "Component":
                component_classes.add(name)

    check(BUILTIN_COMPONENTS <= component_classes,
          f"missing built-in component classes: {sorted(BUILTIN_COMPONENTS - component_classes)}")

    scene_files = sorted(ROOT.rglob("*.sparkscene")) + sorted(ROOT.rglob("*.sparkprefab"))
    check(len(scene_files) >= 1, "no scene files found")

    for scene_path in scene_files:
        rel = scene_path.relative_to(ROOT)
        data = json.loads(scene_path.read_text(encoding="utf-8"))
        check(data.get("format") == 1, f"{rel}: format must be 1")

        ids = [obj["id"] for obj in data["objects"]]
        check(len(ids) == len(set(ids)), f"{rel}: duplicate object ids")
        check(0 not in ids, f"{rel}: object id 0 is reserved for 'no parent'")

        for obj in data["objects"]:
            for component in obj.get("components", []):
                kind = component["type"]
                check(kind in component_classes,
                      f"{rel}: '{obj['name']}' uses component '{kind}' which no class provides")

        for obj in data["objects"]:
            parent = obj.get("parent", 0)
            check(parent == 0 or parent in ids,
                  f"{rel}: '{obj['name']}' points at missing parent id {parent}")

            transform = obj.get("transform", {})
            for key in ("position", "rotation", "scale"):
                check(len(transform.get(key, [])) == 3, f"{rel}: '{obj['name']}' transform.{key} needs 3 values")

        print(f"  {rel}: {len(ids)} objects")

    for project_path in sorted(ROOT.rglob("*.sparkproj")):
        rel = project_path.relative_to(ROOT)
        data = json.loads(project_path.read_text(encoding="utf-8"))
        entry = data.get("entryScene", "")
        check(bool(entry), f"{rel}: no entryScene")
        check((project_path.parent / entry).is_file(), f"{rel}: entryScene '{entry}' does not exist")

        mode = data.get("graphics", {}).get("mode")
        check(mode in ("Adaptive", "Fixed"), f"{rel}: graphics.mode must be Adaptive or Fixed, got {mode}")
        print(f"  {rel}: entry {entry}, graphics {mode}")


# --------------------------------------------------------------------- C# sources

def strip_code(text: str) -> str:
    """Blank out comments and literals so delimiter counting is not fooled by them."""
    out: list[str] = []
    i, n = 0, len(text)

    while i < n:
        char = text[i]

        # Raw string literal: """ ... """ (or more quotes).
        run = 0
        while i + run < n and text[i + run] == '"':
            run += 1
        if run >= 3:
            closer = '"' * run
            end = text.find(closer, i + run)
            i = n if end == -1 else end + run
            out.append(" ")
            continue

        if char == "/" and i + 1 < n and text[i + 1] == "/":
            end = text.find("\n", i)
            i = n if end == -1 else end
            continue

        if char == "/" and i + 1 < n and text[i + 1] == "*":
            end = text.find("*/", i + 2)
            i = n if end == -1 else end + 2
            continue

        if char == "@" and i + 1 < n and text[i + 1] == '"':
            i += 2
            while i < n:
                if text[i] == '"':
                    if i + 1 < n and text[i + 1] == '"':
                        i += 2
                        continue
                    i += 1
                    break
                i += 1
            out.append(" ")
            continue

        if char == '"':
            i += 1
            while i < n:
                if text[i] == "\\":
                    i += 2
                    continue
                if text[i] == '"':
                    i += 1
                    break
                i += 1
            out.append(" ")
            continue

        if char == "'":
            i += 1
            while i < n:
                if text[i] == "\\":
                    i += 2
                    continue
                if text[i] == "'":
                    i += 1
                    break
                i += 1
            out.append(" ")
            continue

        out.append(char)
        i += 1

    return "".join(out)


def validate_sources() -> None:
    section("C# sources")

    sources = sorted((ROOT / "src").rglob("*.cs")) + sorted((ROOT / "tests").rglob("*.cs"))
    check(len(sources) >= 25, f"expected at least 25 C# files, found {len(sources)}")

    for source in sources:
        rel = source.relative_to(ROOT)
        text = source.read_text(encoding="utf-8")
        code = strip_code(text)

        for opener, closer in (("{", "}"), ("(", ")"), ("[", "]")):
            count = code.count(opener) - code.count(closer)
            check(count == 0, f"{rel}: unbalanced '{opener}{closer}' (off by {count})")

        # namespace must match the project the file lives in
        expected = source.parent.name
        match = re.search(r"^namespace\s+([\w.]+)\s*;", text, re.M)
        check(match is not None, f"{rel}: no file-scoped namespace declaration")
        if match:
            found_ns = match.group(1)
            check(found_ns == expected, f"{rel}: namespace '{found_ns}' should be '{expected}'")

    print(f"  {len(sources)} files: delimiters balanced, namespaces match folders")

    # The three things the plan promises must exist as real types, not just prose.
    engine = (ROOT / "src" / "Spark.Engine").rglob("*.cs")
    engine_text = "\n".join(p.read_text(encoding="utf-8") for p in engine)
    for member in ("public virtual void Awake", "public virtual void Start", "public virtual void Update",
                   "public virtual void FixedUpdate", "public virtual void LateUpdate"):
        check(member in engine_text, f"Component is missing the lifecycle hook '{member}'")

    rendering_text = "\n".join(p.read_text(encoding="utf-8")
                               for p in (ROOT / "src" / "Spark.Rendering").rglob("*.cs"))
    for member in ("HardwareProfile", "QualityScaler", "FrameGovernor",
                   "IRenderBackend", "NullRenderBackend", "IHardwareProbe", "QualityTable"):
        check(re.search(r"\b(class|record|interface|struct)\s+" + member + r"\b", rendering_text) is not None,
              f"Spark.Rendering does not declare the type '{member}'")

    print("  lifecycle hooks and adaptive-graphics types all present")
    # Every type referenced in a `new`, base-class or typeof position must resolve to a type declared
    # here or to the BCL. This catches the rename-one-file-and-break-three-others class of error, which
    # is otherwise only visible to a compiler.
    declared = set()
    declare = re.compile(r"\b(?:class|(?:record\s+)?struct|record|interface|enum)\s+(\w+)")
    for text in (p.read_text(encoding="utf-8") for p in sources):
        declared.update(m.group(1) for m in declare.finditer(text))

    from_bcl = {
        "Array", "Math", "MathF", "Console", "Exception", "ArgumentException", "ArgumentNullException",
        "ArgumentOutOfRangeException", "InvalidOperationException", "FileNotFoundException",
        "InvalidDataException", "NotSupportedException", "Stack", "List", "Dictionary", "HashSet",
        "Action", "Func", "Guid", "Type", "FieldInfo", "Attribute", "StringComparer", "StringComparison",
        "NumberStyles", "CultureInfo", "JsonSerializerOptions", "JsonSerializer", "JsonNamingPolicy",
        "JsonStringEnumConverter", "JsonIgnore", "JsonElement", "JsonValueKind", "JsonCommentHandling",
        "Stream", "FileStream", "File", "Directory", "Path", "Stopwatch", "OperatingSystem",
        "RuntimeInformation", "Delegate", "IEquatable", "IComparable", "Index", "Nullable", "GC",
        "CompilerGeneratedAttribute", "DirectoryInfo", "FileInfo", "SearchOption", "StreamReader",
        "T",
        # C# keyword aliases, which is what `typeof(bool)` and friends are written with.
        "bool", "byte", "sbyte", "short", "ushort", "int", "uint", "long", "ulong", "float",
        "double", "decimal", "char", "string", "object", "void",
    }

    referenced: dict[str, str] = {}
    for source in sources:
        text = source.read_text(encoding="utf-8")
        rel = source.relative_to(ROOT).as_posix()
        for pattern in (r"\bnew\s+([A-Z]\w*)\s*[\(\{<]",
                        r"class\s+\w+\s*(?:<[^>]*>)?\s*:\s*([\w.]+)",
                        r"GetCustomAttribute<(\w+)>",
                        r"\btypeof\((\w+)\)"):
            for match in re.finditer(pattern, text):
                name = match.group(1).split(".")[-1]
                if name not in declared and name not in from_bcl:
                    referenced.setdefault(name, rel)

    for name, origin in sorted(referenced.items()):
        check(False, f"{origin}: references type '{name}' which is not declared in this repository")

    print(f"  {len(declared)} declared types; every referenced type resolves")

    # A typo in a `using` silently removes every type it brought in.
    known_namespaces = {m.group(1) for text in (p.read_text(encoding="utf-8") for p in sources)
                        for m in re.finditer(r"^namespace\s+([\w.]+)\s*;", text, re.M)}
    for source in sources:
        text = source.read_text(encoding="utf-8")
        rel = source.relative_to(ROOT).as_posix()
        for match in re.finditer(r"^using\s+([\w.]+)\s*;", text, re.M):
            namespace = match.group(1)
            if namespace.startswith("System"):
                continue
            check(namespace in known_namespaces, f"{rel}: using '{namespace}' is not a namespace in this repository")

    print(f"  {len(known_namespaces)} namespaces; every non-System using resolves")



# --------------------------------------------------------------------- docs

def validate_docs() -> None:
    section("Documentation")

    docs = sorted((ROOT / "docs").glob("*.md")) + [ROOT / "README.md"]
    check(len(docs) >= 7, f"expected at least 7 documents, found {len(docs)}")

    link = re.compile(r"\[[^\]]*\]\(([^)]+)\)")
    for doc in docs:
        rel = doc.relative_to(ROOT)
        for target in link.findall(doc.read_text(encoding="utf-8")):
            if target.startswith(("http://", "https://", "#")):
                continue
            resolved = (doc.parent / target.split("#")[0]).resolve()
            check(resolved.exists(), f"{rel}: broken link to {target}")

    readme = (ROOT / "README.md").read_text(encoding="utf-8")
    for phrase in ("Adaptive", "quality-tiers.json", "dotnet"):
        check(phrase in readme, f"README does not mention '{phrase}'")

    print(f"  {len(docs)} documents, all relative links resolve")


# --------------------------------------------------------------------- preview

def validate_preview() -> None:
    section("Browser preview")

    preview = ROOT / "preview"
    if not check(preview.is_dir(), "preview/ is missing"):
        return

    node = shutil.which("node")
    if node is None:
        print("  skipped: node is not on PATH")
        return

    # The preview ports the C# adaptive-graphics code; these run the port against the real quality
    # table, so a change to the data file that breaks the documented tiers fails here.
    for script in ("tools/check-quality.mjs", "tools/check-preview.mjs"):
        result = subprocess.run([node, str(preview / script)], capture_output=True, text=True)
        tail = [line for line in result.stdout.strip().splitlines() if line.strip()]
        status = tail[-1] if tail else "(no output)"
        check(result.returncode == 0, f"node {script} failed: {status} {result.stderr.strip()[:300]}")
        print(f"  {script}: {status}")

    # node_modules is a build input, not source: it must never be committed.
    gitignore = (ROOT / ".gitignore").read_text(encoding="utf-8")
    check("node_modules" in gitignore, ".gitignore does not exclude preview/node_modules")
    print("  node_modules stays out of git")


# --------------------------------------------------------------------- main

def main() -> int:
    print("Spark repository validator")
    print("=" * 40)

    projects = validate_projects()
    validate_solution(projects)
    validate_quality_table()
    validate_scenes()
    validate_sources()
    validate_docs()
    validate_preview()

    print()
    print("=" * 40)
    if FAILURES:
        print(f"FAILED — {CHECKS - len(FAILURES)}/{CHECKS} checks passed\n")
        for failure in FAILURES:
            print(f"  ✗ {failure}")
        return 1

    print(f"PASSED — {CHECKS} checks")
    return 0


if __name__ == "__main__":
    sys.exit(main())
