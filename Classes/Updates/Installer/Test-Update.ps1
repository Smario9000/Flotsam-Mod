# Exercise the actual embedded helper on Windows without game files or Epic.
$ErrorActionPreference = 'Stop'
$build = (Resolve-Path 'bin/Release/net472/FlotsamMod.dll').Path
$root = Join-Path $env:RUNNER_TEMP ("Flotsam test " + [guid]::NewGuid())
$mods = New-Item -ItemType Directory -Path "$root\Mods" -Force
$compiler = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
@'
using System;
using System.IO;
using System.Threading;
public class FakeGame {
    public static void Main(string[] args) {
        var root = AppDomain.CurrentDomain.BaseDirectory;
        if (args.Length == 0) {
            if (Environment.GetEnvironmentVariable("MELONLOADER_LOADED") != null) return;
            var version = System.Diagnostics.FileVersionInfo.GetVersionInfo(Path.Combine(root,"Mods","FlotsamMod.dll")).ProductVersion;
            if (File.ReadAllText(Path.Combine(root,"install","pending")) != version) return;
            File.WriteAllText(Path.Combine(root, "restarted"), "yes");
            File.WriteAllText(Path.Combine(root,"install","loaded"),version);
            return;
        }
        using (File.OpenRead(Path.Combine(root, "Mods", "FlotsamMod.dll"))) {
            File.WriteAllText(Path.Combine(root, "running"), "yes");
            for (int i=0; i<300 && !File.Exists(Path.Combine(root, "quit")); i++) Thread.Sleep(100);
        }
    }
}
'@ | Set-Content "$root\Game.cs"
'[assembly:System.Reflection.AssemblyVersion("0.0.1.16")] public class Old {}' | Set-Content "$root\Old.cs"
$target = Join-Path $mods.FullName "FlotsamMod.dll"
Push-Location $root
& $compiler /nologo /target:library /out:Mods\FlotsamMod.dll Old.cs
if ($LASTEXITCODE) { throw "Old mod build failed" }
& $compiler /nologo /target:winexe /out:Flotsam.exe Game.cs
if ($LASTEXITCODE) { throw "Stand-in game build failed" }
Pop-Location
$old = (Get-FileHash $target).Hash
$hash = (Get-FileHash $build).Hash
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($build).ProductVersion
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($build))
$stream = $assembly.GetManifestResourceStream('FlotsamMod.Installer.exe')
$buffer = New-Object IO.MemoryStream
$stream.CopyTo($buffer)
[IO.File]::WriteAllBytes("$root\Installer.exe", $buffer.ToArray())
function Wait-TestFile([string]$name) {
    for ($i=0; $i -lt 150; $i++) {
        if (Test-Path "$root\$name") { return }
        Start-Sleep -Milliseconds 100
    }
    throw "Timed out waiting for $name"
}
foreach ($mode in 'cancel','install') {
    $work = New-Item -ItemType Directory -Path "$root\$mode"
    Copy-Item "$root\Installer.exe" "$work\Installer.exe"
    Copy-Item $build "$work\FlotsamMod.download"
    $game = Start-Process "$root\Flotsam.exe" -ArgumentList waiting -PassThru
    Wait-TestFile running
    $env:MELONLOADER_LOADED = "1"
    $helper = Start-Process "$work\Installer.exe" -ArgumentList $game.Id,$version,$hash -PassThru
    Remove-Item Env:MELONLOADER_LOADED
    Wait-TestFile "$mode\ready"
    if ($mode -eq 'install') { Set-Content "$work\install" confirmed }
    if ((Get-FileHash $target).Hash -ne $old) { throw "Premature swap" }
    Set-Content "$root\quit" stop
    if (!$helper.WaitForExit(15000)) { throw "Installer timed out" }
    if ($mode -eq 'cancel') {
        if ((Get-FileHash $target).Hash -ne $old -or (Test-Path "$root\restarted")) { throw "Cancellation failed" }
        Remove-Item "$root\quit","$root\running"
    } else {
        Wait-TestFile restarted
        if ((Get-FileHash $target).Hash -ne $hash -or (Get-FileHash "$root\Backups\FlotsamMod-0.0.1.16.dll").Hash -ne $old) {
            throw "Installed file or backup is incorrect"
        }
    }
    Write-Output "Verified $mode"
}

# Check the shared ordering logic inside the actual embedded helper.
$parser = [Reflection.Assembly]::Load($buffer.ToArray()).GetType('FlotsamModInstaller.ReleaseId').GetMethod('Parse', [Reflection.BindingFlags]'NonPublic,Static')
$last = $null
foreach ($label in '0.0.1.16','0.0.1.16_hotfix-1','0.0.1.16_hotfix-2','0.0.1.16_hotfix-9','0.0.1.16_hotfix-10','0.0.1.17','0.0.2.0','0.0.2.0_hotfix-1','0.0.2.1') {
    $current = $parser.Invoke($null, @($label))
    if ($current.ToString() -ne $label -or ($last -and $current.CompareTo($last) -le 0)) {
        throw "Release ordering failed at $label"
    }
    $last = $current
}
