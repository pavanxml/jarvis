$ErrorActionPreference='Stop'
Set-Location -LiteralPath "$PSScriptRoot\..\.."
$env:JAVA_HOME=Split-Path -Parent (Split-Path -Parent (Get-Command java.exe).Source)
$sdk="$env:LOCALAPPDATA\Android\Sdk"
$bt="$sdk\build-tools\36.0.0"
$api="$sdk\platforms\android-36\android.jar"
$out=(New-Item -ItemType Directory -Force checks\test-apk).FullName
if(!(Test-Path checks\audio\David-1.wav)){throw 'Run tests/media-voices.ps1 first.'}
$cp="android\build\v1.4.3-lite\app.jar;android\deps\vosk\classes.jar;android\deps\jna\classes.jar"
function Assert-TestTool([string]$label){if($LASTEXITCODE -ne 0){throw "$label failed"}}
New-Item -ItemType Directory -Force "$out\classes","$out\dex" |Out-Null
& "$bt\aapt2.exe" link -o "$out\raw.apk" -I $api --manifest tests\android\AndroidManifest.xml -A checks\audio
Assert-TestTool 'resources'
& javac -J-Xmx96m -encoding UTF-8 -source 8 -target 8 -Xlint:-options -classpath "$api;$cp" -d "$out\classes" tests\android\AssistantChecks.java
Assert-TestTool 'javac'
& jar cf "$out\qa.jar" -C "$out\classes" .
Assert-TestTool 'jar'
& java -Xmx128m -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --lib $api --classpath android\build\v1.4.3-lite\app.jar --classpath android\deps\vosk\classes.jar --min-api 26 --output "$out\dex" "$out\qa.jar"
Assert-TestTool 'dex'
$zip=[IO.Compression.ZipFile]::Open("$out\raw.apk",[IO.Compression.ZipArchiveMode]::Update)
try{[void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,"$out\dex\classes.dex",'classes.dex')}finally{$zip.Dispose()}
& "$bt\zipalign.exe" -f 4 "$out\raw.apk" "$out\aligned.apk"
Assert-TestTool 'align'
$pw=Get-Content -LiteralPath "$HOME\.android\jarvis-pavanxml.dpapi" |ConvertTo-SecureString
try{
    $env:JARVIS_STORE_PASS=[System.Net.NetworkCredential]::new('',$pw).Password
    & java -Xmx80m -jar "$bt\lib\apksigner.jar" sign --ks "$HOME\.android\jarvis-pavanxml.p12" --ks-pass env:JARVIS_STORE_PASS --v4-signing-enabled false --out "$out\qa.apk" "$out\aligned.apk"
    Assert-TestTool 'sign'
}finally{$env:JARVIS_STORE_PASS=$null}
