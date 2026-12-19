param([switch]$Test, [switch]$TestAI, [string]$Destination = (Join-Path $PSScriptRoot '..\outputs'))
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$speech = Get-ChildItem -LiteralPath "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Speech" -Filter 'System.Speech.dll' -Recurse | Select-Object -First 1
if (!$speech -or !(Test-Path -LiteralPath $compiler)) { throw 'Install Windows .NET Framework 4.8 including System.Speech.' }
$work = Join-Path $PSScriptRoot '..\checks\windows'
New-Item -ItemType Directory -Path $work,$Destination -Force | Out-Null
$icon = Join-Path $work 'jarvis.ico'
$png = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot '..\public\icon-192.png'))
# A single PNG-backed Windows icon, taken from the same asset as the PWA.
[IO.File]::WriteAllBytes($icon, [byte[]](@(0,0,1,0,1,0,192,192,0,0,1,0,32,0) + [BitConverter]::GetBytes($png.Length) + @(22,0,0,0) + $png))
$sources = @((Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File).FullName)
$options = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/warnaserror+',"/win32icon:$icon","/reference:$($speech.FullName)",
    "/reference:$framework\WPF\UIAutomationClient.dll","/reference:$framework\WPF\UIAutomationTypes.dll","/reference:$framework\WPF\WindowsBase.dll",
    '/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll','/reference:System.Web.Extensions.dll',"/win32manifest:$PSScriptRoot\app.manifest")
if ($Test -or $TestAI) {
    $tester = Join-Path $work 'JarvisTests.exe'
    & $compiler @options /target:exe /main:Jarvis.Tests "/out:$tester" @sources "$PSScriptRoot\tests\Tests.cs"
    if ($LASTEXITCODE) { throw 'Test compilation failed.' }
    if ($TestAI) {
        $sample=Join-Path $work 'JarvisSample.exe'
        & $compiler @options /target:winexe /main:Jarvis.Tests "/out:$sample" @sources "$PSScriptRoot\tests\Tests.cs"
        if ($LASTEXITCODE) { throw 'Sample compilation failed.' }
        & $tester --ai
        if ($LASTEXITCODE) { throw 'Local AI checks failed.' }
    }
    if ($Test) {
        & $tester
        if ($LASTEXITCODE) { throw 'Windows checks failed.' }
    }
}
$exe = Join-Path $Destination 'JARVIS-Windows.exe'
& $compiler @options /target:winexe "/out:$exe" @sources
if ($LASTEXITCODE) { throw 'Windows build failed.' }
if ($Test) {
    $check = Start-Process -FilePath $exe -ArgumentList '--check' -Wait -PassThru -WindowStyle Hidden
    if ($check.ExitCode -ne 0) { throw 'The packaged Windows UI or English speech engine did not initialize.' }
    Write-Output 'PASS packaged app starts with microphone off'
}
Write-Output (Resolve-Path -LiteralPath $exe).Path
