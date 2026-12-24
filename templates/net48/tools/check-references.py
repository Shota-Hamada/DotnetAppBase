"""A01/A02 の補助検査。MSBuild の評価済み ProjectReference を入力にする。"""
import json
import pathlib
import subprocess
import sys

root = pathlib.Path(__file__).resolve().parents[1]
dotnet = sys.argv[1] if len(sys.argv) > 1 else "dotnet"
allowed = {
    "TemplateApp.Core": set(),
    "TemplateApp.Infrastructure": {"TemplateApp.Core"},
    "TemplateApp.Bootstrap": {"TemplateApp.Core", "TemplateApp.Infrastructure"},
    "TemplateApp.Cli": {"TemplateApp.Core", "TemplateApp.Bootstrap"},
}

def validate(name, references):
    unexpected = set(references) - allowed[name]
    if unexpected:
        raise ValueError(f"{name} の禁止参照 {sorted(unexpected)}")

# 禁止参照を加えた入力が検出されることも確認する。
try:
    validate("TemplateApp.Core", ["TemplateApp.Infrastructure"])
except ValueError:
    pass
else:
    raise AssertionError("禁止参照の検出に失敗")

for project in sorted((root / "src").glob("*/*.csproj")):
    result = subprocess.run(
        [dotnet, "msbuild", str(project), "-getItem:ProjectReference,Reference"],
        check=True, capture_output=True, text=True,
    )
    items = json.loads(result.stdout)["Items"]
    references = [pathlib.Path(item["FullPath"]).stem for item in items["ProjectReference"]]
    validate(project.stem, references)
    framework = {"mscorlib", "System", "System.Core", "System.Data", "System.Drawing",
                 "System.Xml", "System.Xml.Linq", "System.Runtime.Serialization",
                 "System.Numerics", "System.IO.Compression.FileSystem"}
    explicit = [item for item in items["Reference"]
                if item["Identity"] not in framework or item.get("HintPath")]
    # 明示DLLは所有するAdapter/ホストだけが参照する。TFMと実資産は別途確認する。
    permitted = {("TemplateApp.Cli", "ApplicationLogging"),
                 ("TemplateApp.Infrastructure", "OmniFileAccess")}
    if any((project.stem, item["Identity"]) not in permitted for item in explicit):
        raise ValueError("明示DLL参照を個別確認してください")
    print(f"PASS {project.stem} -> {references}")
