"""実CLIの起動と入出力を検査する。DLL補助実行時のみ --dotnet を指定する。"""
import argparse
import json
import os
import pathlib
import shutil
import subprocess
import tempfile

parser = argparse.ArgumentParser()
parser.add_argument("cli", type=pathlib.Path)
parser.add_argument("--dotnet")
args = parser.parse_args()
source = args.cli.resolve()
root = pathlib.Path(__file__).resolve().parents[1]
count = 0

with tempfile.TemporaryDirectory(prefix="TemplateApp-cli-") as temp:
    work = pathlib.Path(temp)
    app = work / "app"
    shutil.copytree(source.parent, app)
    cli = app / source.name
    config = json.loads((root / "examples/application.Development.example.json").read_text())
    log_config = json.loads((root / "examples/applicationlogging.example.json").read_text())
    (work / "input.sql").write_text("select fixed", encoding="utf-8")
    environment = dict(os.environ, DOTNETAPPBASE_PROFILE="Development")
    executable = [args.dotnet, str(cli)] if args.dotnet else [str(cli)]
    base = ["sql-export", "--db", "MainDb", "--sql", "input.sql", "--csv", "output.csv",
            "--config", "settings.json", "--non-interactive", "--format", "json"]

    def run(arguments, code, profile="Development"):
        global count
        result = subprocess.run(executable + arguments, cwd=work,
                                env=dict(environment, DOTNETAPPBASE_PROFILE=profile),
                                capture_output=True, text=True, timeout=30)
        assert result.returncode == code, (arguments, result.returncode, result.stdout, result.stderr)
        count += 1
        return result

    # helpは設定なしで起動でき、引数不備もログ初期化前に判定される。
    result = run(["--help"], 0)
    assert "sql-export" in result.stdout
    run([], 2)
    run(["sql-export"], 2)
    run(base + ["--quiet", "--verbose"], 2)
    run(base + ["--output", "input.sql"], 2)
    run(base, 1)  # 業務設定がまだない
    (work / "settings.json").write_text(json.dumps(config), encoding="utf-8")
    run(base, 1)  # ログ設定がまだない
    (app / "applicationlogging.json").write_text(json.dumps(log_config), encoding="utf-8")
    run(base, 1, "Production")
    invalid = dict(config, Environment="Development", Unknown="secret-fixture")
    (work / "settings.json").write_text(json.dumps(invalid), encoding="utf-8")
    result = run(base, 1)
    assert "secret-fixture" not in result.stdout + result.stderr
    (work / "settings.json").write_text(json.dumps(config), encoding="utf-8")

    result = run(base, 0)
    payload = json.loads(result.stdout)
    assert payload["Mode"] == "Fake" and payload["RowCount"] == 1
    assert "Fake" in result.stderr and "処理開始" not in result.stdout
    expected = b"Id,Name\r\n1,Sample\r\n"
    assert (work / "output.csv").read_bytes() == expected
    log_files = list((app / "logs").glob("*.jsonl"))
    assert len(log_files) == 1
    records = [json.loads(line) for file in log_files for line in file.read_text(encoding="utf-8").splitlines()]
    # 終了時のFlushで最終マーカーがファイル末尾まで到達したことを確認する。
    assert "処理終了" in records[-1]["message"]
    assert "secret-fixture" not in json.dumps(records, ensure_ascii=False)

    result = run(base, 1)
    assert not result.stdout and (work / "output.csv").read_bytes() == expected
    (work / "metadata.json").write_text("existing", encoding="utf-8")
    second = [value if value != "output.csv" else "second.csv" for value in base]
    result = run(second + ["--output", "metadata.json"], 1)
    assert "CSV確定済み" in result.stderr
    assert (work / "second.csv").read_bytes() == expected
    assert (work / "metadata.json").read_text() == "existing"
    assert not list(work.glob("*.tmp"))

    invalid_log = json.loads(json.dumps(log_config))
    invalid_log["ApplicationLogging"]["File"]["DirectoryPath"] = str(work / "input.sql")
    (app / "applicationlogging.json").write_text(json.dumps(invalid_log), encoding="utf-8")
    third = [value if value != "output.csv" else "third.csv" for value in base]
    result = run(third, 1)
    assert not (work / "third.csv").exists()
print(f"実プロセス試験 {count}件成功")
