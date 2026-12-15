param([switch]$Lite)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$javaHome=Split-Path -Parent (Split-Path -Parent (Get-Command java.exe).Source)
$sdk=if($env:ANDROID_HOME){$env:ANDROID_HOME}else{"$env:LOCALAPPDATA\Android\Sdk"}
$bt="$sdk\build-tools\36.0.0"
$api="$sdk\platforms\android-36\android.jar"
$deps="$PSScriptRoot\deps"
$name=if($Lite){'JARVIS-Lite'}else{'JARVIS'}
$manifest=if($Lite){'lite\AndroidManifest.xml'}else{'AndroidManifest.xml'}
$out="$PSScriptRoot\build\v1.4.2"
if($Lite){$out+='-lite'}
$web=(Resolve-Path ..\public).Path
if(Test-Path -LiteralPath "$web\personal"){throw "Private assets must never be present in public"}
$output=(New-Item -ItemType Directory -Force -Path ..\..\outputs).FullName
$env:JAVA_HOME=$javaHome
function Assert-JarvisToolSuccess([string]$step){if ($LASTEXITCODE -ne 0) {throw "$step failed ($LASTEXITCODE)"}}
New-Item -ItemType Directory -Force -Path "$out\classes","$out\dex" | Out-Null
if(!(Test-Path -LiteralPath "$deps\model.zip")){& "$PSScriptRoot\deps.ps1"}
if((Get-FileHash "$deps\model.zip").Hash -ne '30F26242C4EB449F948E42CB302DD7A686CB29A3423A8367F99FF41780942498'){throw "Unexpected model hash"}
Copy-Item -LiteralPath "$web\icon-192.png" -Destination "$PSScriptRoot\res\drawable\launcher.png"
& "$bt\aapt2.exe" compile --dir res -o "$out\res.zip"
Assert-JarvisToolSuccess 'compile resources'
& "$bt\aapt2.exe" link -o "$out\raw.apk" -I $api --manifest $manifest -A $web "$out\res.zip"
Assert-JarvisToolSuccess 'link resources'
$sources=(Get-ChildItem -File -Filter '*.java').FullName
& "$javaHome\bin\javac.exe" -encoding UTF-8 -source 8 -target 8 -Xlint:-options -classpath "$api;$deps\vosk\classes.jar;$deps\jna\classes.jar" -d "$out\classes" $sources
Assert-JarvisToolSuccess 'compile app'
& "$javaHome\bin\jar.exe" cf "$out\app.jar" -C "$out\classes" .
Assert-JarvisToolSuccess 'class packaging'
& "$javaHome\bin\java.exe" -Xmx384m -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --lib $api --min-api 26 --output "$out\dex" "$out\app.jar" "$deps\vosk\classes.jar" "$deps\jna\classes.jar"
Assert-JarvisToolSuccess 'dex'
$zip=[IO.Compression.ZipFile]::Open("$out\raw.apk",[IO.Compression.ZipArchiveMode]::Update)
try{
    if($zip.GetEntry('assets/personal/gemini.key')){throw 'Private credentials in public build'}
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,"$out\dex\classes.dex",'classes.dex')
    if(!$Lite){
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,"$deps\model.zip",'assets/model.zip',[IO.Compression.CompressionLevel]::NoCompression)
        foreach ($abi in @('arm64-v8a','armeabi-v7a','x86_64','x86')){
            foreach($library in @('jna','vosk')){
                $lib=Get-ChildItem -LiteralPath "$deps\$library\jni\$abi" -File -Filter '*.so'
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$lib.FullName,"lib/$abi/$($lib.Name)")
            }
        }
    }
}finally{$zip.Dispose()}
& "$bt\zipalign.exe" -f -P 16 4 "$out\raw.apk" "$out\aligned.apk"
Assert-JarvisToolSuccess 'alignment'
$key="$HOME\.android\jarvis-pavanxml.p12"
$pass="$HOME\.android\jarvis-pavanxml.dpapi"
if(!(Test-Path $pass) -and !(Test-Path $key)){
    $bytes=[byte[]]::new(32)
    [Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
    ConvertTo-SecureString -String ([Convert]::ToBase64String($bytes)) -AsPlainText -Force | ConvertFrom-SecureString | Set-Content -LiteralPath $pass
}
$pw=Get-Content -LiteralPath $pass | ConvertTo-SecureString
try{
    $env:JARVIS_STORE_PASS=[System.Net.NetworkCredential]::new('',$pw).Password
    if(!(Test-Path $key)){
        & "$javaHome\bin\keytool.exe" -genkeypair -keystore $key -storepass:env JARVIS_STORE_PASS -alias jarvis -keyalg RSA -keysize 3072 -validity 10000 -dname 'CN=JARVIS Personal'
        Assert-JarvisToolSuccess 'signing key generation'
    }
    & "$javaHome\bin\java.exe" -jar "$bt\lib\apksigner.jar" sign --ks $key --ks-pass env:JARVIS_STORE_PASS --v4-signing-enabled false --out "$output\$name-1.4.2.apk" "$out\aligned.apk"
    Assert-JarvisToolSuccess 'sign'
}finally{$env:JARVIS_STORE_PASS=$null}
& "$javaHome\bin\java.exe" -jar "$bt\lib\apksigner.jar" verify --verbose --min-sdk-version 26 --max-sdk-version 36 "$output\$name-1.4.2.apk"
Assert-JarvisToolSuccess 'signature check'
& "$bt\zipalign.exe" -c -P 16 4 "$output\$name-1.4.2.apk"
Assert-JarvisToolSuccess 'signed alignment'
Get-Item -LiteralPath "$output\$name-1.4.2.apk" | Select-Object Name,Length
