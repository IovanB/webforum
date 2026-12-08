#!/usr/bin/env python3
"""Compile temporary probes against the repository's actual async analyzer and editorconfig."""

import argparse
from pathlib import Path
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", default="dotnet")
    parser.add_argument("--configuration", default="Release")
    args = parser.parse_args()
    repository = Path(__file__).resolve().parents[1]
    analyzer = repository / "WebForum/Analyzers/bin" / args.configuration / "netstandard2.0/WebForum.Analyzers.dll"
    if not analyzer.is_file():
        parser.error("Build WebForum/WebForum.slnx before running the async-policy checks.")

    cases = [
        ("configured Task and ValueTask", True,
         "await task.ConfigureAwait(false); await valueTask.ConfigureAwait(false);"),
        ("configured async disposal declaration", True,
         "var resource = new AwaitPolicyProbe(); await using var lifetime = resource.ConfigureAwait(false);"),
        ("configured async disposal statement", True,
         "await using (new AwaitPolicyProbe().ConfigureAwait(false)) { }"),
        ("configured async enumeration", True,
         "await foreach (var item in Items().ConfigureAwait(false)) { }"),
        ("configured enumeration with cancellation", True,
         "await foreach (var item in Items().ConfigureAwait(false).WithCancellation(CancellationToken.None)) { }"),
        ("configured deconstructing enumeration", True,
         "await foreach (var (first, second) in Pairs().ConfigureAwait(false)) { }"),
        ("missing Task configuration", False, "await task;"),
        ("missing ValueTask configuration", False, "await valueTask;"),
        ("ConfigureAwait(true)", False, "await task.ConfigureAwait(true);"),
        ("nonconstant configuration", False, "await task.ConfigureAwait(capture);"),
        ("missing async disposal declaration configuration", False,
         "await using var resource = new AwaitPolicyProbe();"),
        ("missing async disposal statement configuration", False,
         "await using (new AwaitPolicyProbe()) { }"),
        ("async disposal with ConfigureAwait(true)", False,
         "await using var resource = new AwaitPolicyProbe().ConfigureAwait(true);"),
        ("missing async enumeration configuration", False,
         "await foreach (var item in Items()) { }"),
        ("async enumeration with ConfigureAwait(true)", False,
         "await foreach (var item in Items().ConfigureAwait(true)) { }"),
        ("missing deconstructing enumeration configuration", False,
         "await foreach (var (first, second) in Pairs()) { }"),
    ]

    template = """using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

internal sealed class AwaitPolicyProbe : IAsyncDisposable
{
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    private static async IAsyncEnumerable<int> Items()
    {
        await Task.CompletedTask.ConfigureAwait(false);
        yield return 1;
    }
    private static async IAsyncEnumerable<(int, int)> Pairs()
    {
        await Task.CompletedTask.ConfigureAwait(false);
        yield return (1, 2);
    }
    private static async Task Check(Task task, ValueTask valueTask, bool capture)
    {
        BODY
    }
}
"""

    with tempfile.TemporaryDirectory(prefix="webforum-async-policy-") as temporary:
        # Match the compiler's canonical paths when TMPDIR contains symlinks (for example on macOS).
        directory = Path(temporary).resolve()
        shutil.copyfile(repository / ".editorconfig", directory / ".editorconfig")
        project = ET.Element("Project", Sdk="Microsoft.NET.Sdk")
        properties = ET.SubElement(project, "PropertyGroup")
        ET.SubElement(properties, "TargetFramework").text = "net11.0"
        # A diagnostic configured as an error must fail even without warnings-as-errors.
        ET.SubElement(properties, "TreatWarningsAsErrors").text = "false"
        items = ET.SubElement(project, "ItemGroup")
        ET.SubElement(items, "Analyzer", Include=str(analyzer))
        project_file = directory / "AsyncPolicyProbe.csproj"
        ET.ElementTree(project).write(project_file, encoding="unicode")

        for name, should_succeed, body in cases:
            (directory / "AwaitPolicyProbe.cs").write_text(template.replace("BODY", body))
            result = subprocess.run(
                [args.dotnet, "build", str(project_file), "--nologo", "-v:quiet", "-t:Rebuild"],
                stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, check=False,
            )
            has_violation = "error WF0001" in result.stdout
            if should_succeed and result.returncode != 0:
                raise SystemExit(f"FAIL: {name}\n{result.stdout}")
            if not should_succeed and (result.returncode == 0 or not has_violation):
                raise SystemExit(f"FAIL: {name} must fail with WF0001\n{result.stdout}")
            print(f"PASS: {name}", flush=True)
    print(f"All {len(cases)} async-policy compiler checks passed.")


if __name__ == "__main__":
    main()
