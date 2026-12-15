param([string]$Apk="$PSScriptRoot\..\..\outputs\JARVIS-Lite-1.4.3.apk")
$ErrorActionPreference='Stop'
$sdk=if($env:ANDROID_HOME){$env:ANDROID_HOME}else{"$env:LOCALAPPDATA\Android\Sdk"}
$tools="$sdk\build-tools\36.0.0"
$Apk=(Resolve-Path -LiteralPath $Apk).Path
$cert=& java -Xmx96m -jar "$tools\lib\apksigner.jar" verify --min-sdk-version 26 --max-sdk-version 36 --print-certs $Apk
if($LASTEXITCODE -or ($cert -match 'certificate SHA-256 digest:').Count -ne 1 -or
    !($cert -match 'certificate SHA-256 digest: dfb91bbb76f91da9b20a1a731795bc1e20e4058d2f95fca11ef3efcad150e0fe$')){throw 'Unexpected signing identity or invalid signature'}
& "$tools\zipalign.exe" -c -P 16 4 $Apk
if($LASTEXITCODE){throw 'APK alignment'}
$info=& "$tools\aapt2.exe" dump badging $Apk
if($LASTEXITCODE -or !($info -match "^package: name='com\.pavanxml\.jarvisvoice\.lite' versionCode='8' versionName='1\.4\.3'") -or
    !($info -match "^minSdkVersion:'26'") -or !($info -match "^targetSdkVersion:'36'")){throw 'Unexpected package or SDK'}
$permissions=foreach($line in $info){if($line -match "^uses-permission[^:]*: name='([^']+)'"){$Matches[1]}}
$allowed=@('android.permission.INTERNET','android.permission.RECORD_AUDIO','android.permission.MODIFY_AUDIO_SETTINGS',
    'com.android.alarm.permission.SET_ALARM','android.permission.POST_NOTIFICATIONS','android.permission.FOREGROUND_SERVICE',
    'android.permission.FOREGROUND_SERVICE_MICROPHONE')
if(Compare-Object $allowed $permissions){throw 'Unexpected permissions'}
$manifest=(& "$tools\aapt2.exe" dump xmltree $Apk --file AndroidManifest.xml) -join [Environment]::NewLine
if($LASTEXITCODE -or [regex]::Matches($manifest,'E: (activity|service|receiver|provider|activity-alias) \(').Count -ne 2 -or
    $manifest -notmatch '(?s)E: service [^<]+?\.WakeService".*?android:exported\(\w+\)=false.*?E: activity .*?\.MainActivity".*?android:exported\(\w+\)=true'){
    throw 'Only a private wake service and launcher activity are permitted'
}
function Get-JarvisEntryHash($entry){
    $s=$entry.Open()
    try{(Get-FileHash -InputStream $s).Hash}finally{$s.Dispose()}
}
function Read-JarvisEntryBytes($entry){
    $s=$entry.Open()
    try{$bytes=[byte[]]::new($entry.Length);$s.ReadExactly($bytes,0,$bytes.Length);return ,$bytes}finally{$s.Dispose()}
}
$zip=[IO.Compression.ZipFile]::OpenRead($Apk)
try{
    $names=$zip.Entries.FullName
    if(($names -match '\.dex$').Count -ne 1 -or ($names -match '(^assets/personal/|\.(key|apk|p12|pem|jks|dpapi)$)')){throw 'Unexpected payload'}
    $dex=[Text.Encoding]::Latin1.GetString((Read-JarvisEntryBytes $zip.GetEntry('classes.dex')))
    if($dex -match 'Lcom/pavanxml/jarvisvoice/(VoiceKeyboard|ReelService|PhoneActivity|PersonalGemini)(;|\$)'){throw 'Legacy code included'}
    if((Get-JarvisEntryHash $zip.GetEntry('assets/model.zip')) -ne '30F26242C4EB449F948E42CB302DD7A686CB29A3423A8367F99FF41780942498'){throw 'Model mismatch'}
    if(($names -match '\.so$').Count -ne 8){throw 'Unexpected native library count'}
    foreach($pkg in 'jna','vosk'){
        $source=Join-Path $PSScriptRoot "..\android\deps\$pkg.zip"
        $lib=if($pkg -eq 'jna'){'libjnidispatch.so'}else{'libvosk.so'}
        $aar=[IO.Compression.ZipFile]::OpenRead($source)
        try{
            foreach($arch in 'arm64-v8a','armeabi-v7a','x86','x86_64'){
                $entry=$zip.GetEntry("lib/$arch/$lib")
                if((Get-JarvisEntryHash $entry) -ne (Get-JarvisEntryHash $aar.GetEntry("jni/$arch/$lib"))){throw "Unexpected $lib on $arch"}
                if($arch -in 'arm64-v8a','x86_64'){
                    $elf=Read-JarvisEntryBytes $entry
                    $start=[BitConverter]::ToInt64($elf,32)
                    $stride=[BitConverter]::ToUInt16($elf,54)
                    $count=[BitConverter]::ToUInt16($elf,56)
                    $loads=0
                    for($i=0;$i -lt $count;$i++){
                        $off=$start+$stride*$i
                        if([BitConverter]::ToUInt32($elf,$off) -ne 1){continue}
                        $loads++
                        if([BitConverter]::ToUInt64($elf,$off+48) -lt 16384){throw "$lib on $arch lacks 16KB alignment"}
                    }
                    if(!$loads){throw "Missing segments in $lib"}
                }
            }
        }finally{$aar.Dispose()}
    }
}finally{$zip.Dispose()}
'PASS signature, SDK, permissions, components, code exclusions, model, 8 libraries and 64-bit page alignment'
(Get-FileHash -LiteralPath $Apk).Hash
