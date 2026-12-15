param([switch]$Lite)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$javaHome=Split-Path -Parent (Split-Path -Parent (Get-Command java.exe).Source)
$sdk=if($env:ANDROID_HOME){$env:ANDROID_HOME}else{"$env:LOCALAPPDATA\Android\Sdk"}
$bt="$sdk\build-tools\36.0.0"
$api="$sdk\platforms\android-36\android.jar"
$deps="$PSScriptRoot\deps"
# The release target is the existing Lite application. Full 1.4.2 is withdrawn.
$name='JARVIS-Lite'
$manifest='lite\AndroidManifest.xml'
$out="$PSScriptRoot\build\v1.4.3-lite"
$work=Join-Path $out ([guid]::NewGuid().ToString("N"))
$web=(Resolve-Path ..\public).Path
if(Test-Path -LiteralPath "$web\personal"){throw "Private assets must never be present in public"}
$output=(New-Item -ItemType Directory -Force -Path ..\..\outputs).FullName
$env:JAVA_HOME=$javaHome
function Assert-JarvisToolSuccess([string]$step){if ($LASTEXITCODE -ne 0) {throw "$step failed ($LASTEXITCODE)"}}
New-Item -ItemType Directory -Force -Path "$work\classes","$work\dex","$work\res\drawable","$work\assets" | Out-Null
& "$PSScriptRoot\deps.ps1"
Copy-Item -LiteralPath "$web\icon-192.png" -Destination "$work\res\drawable\launcher.png"
# Only bundle reviewed local UI resources. Never include private assets or the legacy services.
foreach($asset in 'index.html','style.css','app.js','wake.js','voice.js','orb.js','commands.js','icons.js','manrope.woff2','Manrope-LICENSE.txt','icon-192.png','icon-512.png','apple.png','mask.png','manifest.webmanifest'){
    Copy-Item -LiteralPath "$web\$asset" -Destination "$work\assets"
}
& "$bt\aapt2.exe" compile --dir "$work\res" -o "$work\res.zip"
Assert-JarvisToolSuccess 'compile resources'
& "$bt\aapt2.exe" link -o "$work\raw.apk" -I $api --manifest $manifest -A "$work\assets" "$work\res.zip"
Assert-JarvisToolSuccess 'link resources'
$sources=@('MainActivity.java','Voice.java','Wake.java','WakeService.java','CallControl.java','PhoneRequest.java',
           'AssistantSkills.java','AssistantEngine.java','CommandRecognizer.java','SpokenName.java',
           'DeviceTools.java','DeviceRequest.java','HomeControl.java','Gemini.java')
& "$javaHome\bin\javac.exe" -encoding UTF-8 -source 8 -target 8 -Xlint:-options -classpath "$api;$deps\vosk\classes.jar;$deps\jna\classes.jar" -d "$work\classes" $sources
Assert-JarvisToolSuccess 'compile app'
& "$javaHome\bin\jar.exe" cf "$out\app.jar" -C "$work\classes" .
Assert-JarvisToolSuccess 'class packaging'
& "$javaHome\bin\java.exe" -Xmx384m -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --lib $api --min-api 26 --output "$work\dex" "$out\app.jar" "$deps\vosk\classes.jar" "$deps\jna\classes.jar"
Assert-JarvisToolSuccess 'dex'
$zip=[IO.Compression.ZipFile]::Open("$work\raw.apk",[IO.Compression.ZipArchiveMode]::Update)
try{
    if($zip.GetEntry('assets/personal/gemini.key')){throw 'Private credentials in public build'}
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,"$work\dex\classes.dex",'classes.dex')
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,"$deps\model.zip",'assets/model.zip',[IO.Compression.CompressionLevel]::NoCompression)
    foreach($abi in 'arm64-v8a','armeabi-v7a','x86_64','x86'){
        foreach($library in 'jna','vosk'){
            $lib=if($library -eq 'vosk'){'libvosk.so'}else{'libjnidispatch.so'}
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,"$deps\$library\jni\$abi\$lib","lib/$abi/$lib")
        }
    }
}finally{$zip.Dispose()}
& "$bt\zipalign.exe" -f -P 16 4 "$work\raw.apk" "$work\aligned.apk"
Assert-JarvisToolSuccess 'alignment'
$key="$HOME\.android\jarvis-pavanxml.p12"
$pass="$HOME\.android\jarvis-pavanxml.dpapi"
if(!(Test-Path $pass) -or !(Test-Path $key)){throw "The existing JARVIS signing identity is required for updates."}
$pw=Get-Content -LiteralPath $pass | ConvertTo-SecureString
try{
    $env:JARVIS_STORE_PASS=[System.Net.NetworkCredential]::new('',$pw).Password
    & "$javaHome\bin\java.exe" -jar "$bt\lib\apksigner.jar" sign --ks $key --ks-pass env:JARVIS_STORE_PASS --v4-signing-enabled false --out "$output\$name-1.4.3.apk" "$work\aligned.apk"
    Assert-JarvisToolSuccess 'sign'
}finally{$env:JARVIS_STORE_PASS=$null}
& "$javaHome\bin\java.exe" -jar "$bt\lib\apksigner.jar" verify --verbose --min-sdk-version 26 --max-sdk-version 36 "$output\$name-1.4.3.apk"
Assert-JarvisToolSuccess 'signature check'
& "$bt\zipalign.exe" -c -P 16 4 "$output\$name-1.4.3.apk"
Assert-JarvisToolSuccess 'signed alignment'
Remove-Item -LiteralPath "$work\aligned.apk","$work\raw.apk"
Get-Item -LiteralPath "$output\$name-1.4.3.apk" | Select-Object Name,Length
