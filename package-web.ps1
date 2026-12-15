# Keep the APK out of public so Android builds never include another APK.
$ErrorActionPreference='Stop'
$public=Join-Path $PSScriptRoot 'public'
$output=(New-Item -ItemType Directory -Force -Path "$PSScriptRoot\..\outputs").FullName
$sdk=if($env:ANDROID_HOME){$env:ANDROID_HOME}else{"$env:LOCALAPPDATA\Android\Sdk"}
$bt="$sdk\build-tools\36.0.0"
$files=@{}
$releases=@(
    @{Name='JARVIS-1.4.2.apk';Id='com.pavanxml.jarvisvoice';Sha='7962A3F3FEF3515634636E5C7D48855A1D4D8158FE270745C2F2970F720AB667'},
    @{Name='JARVIS-Lite-1.4.2.apk';Id='com.pavanxml.jarvisvoice.lite';Sha='F6775865AEA068513446527F8AB8CC432D8B5A93660F46DA36F2F61706F90228'}
)
foreach($release in $releases){
    $apk=Get-Item -LiteralPath "$PSScriptRoot\releases\$($release.Name)"
    $archive=[IO.Compression.ZipFile]::OpenRead($apk.FullName)
    try{
        if($archive.Entries.FullName -match '^assets/personal/|\.key$'){throw 'Never publish a private APK.'}
        if($release.Id.EndsWith('.lite')){
            if($archive.Entries.FullName -match '^lib/|^assets/model.zip$'){throw 'Unexpected native assets in Lite'}
        }elseif(!$archive.GetEntry('assets/model.zip')){throw 'Missing voice model'}
    }finally{$archive.Dispose()}
    if((Get-FileHash -LiteralPath $apk.FullName).Hash -ne $release.Sha){throw "Unexpected checksum for $apk"}
    $signer=& java -Xmx96m -jar "$bt\lib\apksigner.jar" verify --min-sdk-version 26 --max-sdk-version 36 --print-certs $apk.FullName
    if($LASTEXITCODE -ne 0 -or !($signer -match 'certificate SHA-256 digest: dfb91bbb76f91da9b20a1a731795bc1e20e4058d2f95fca11ef3efcad150e0fe')){
        throw 'Unexpected JARVIS signature'
    }
    & "$bt\zipalign.exe" -c -P 16 4 $apk.FullName
    if($LASTEXITCODE){throw "Misaligned $apk"}
    $package=& "$bt\aapt2.exe" dump badging $apk.FullName
    if($LASTEXITCODE -or !($package -like "package: name='$($release.Id)' versionCode='7' versionName='1.4.2'*") -or
        !($package -like "minSdkVersion:'26'*") -or !($package -like "launchable-activity: name='com.pavanxml.jarvisvoice.MainActivity'*")){
        throw "Unexpected manifest for $apk"
    }
    $files[$apk.Name]=$apk.FullName
}
foreach($f in Get-ChildItem -LiteralPath $public -File){
    if($f.Name -ne '_headers' -and $f.Extension -notin '.js','.css','.png','.html','.woff2','.txt','.webmanifest','.xml'){
        throw "Unexpected file in public directory: $($f.Name)"
    }
    $files[$f.Name]=$f.FullName
}

$zipPath="$output\JARVIS-web-1.4.2.zip"
$stream=[IO.File]::Create($zipPath)
try{
    $zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
    try{
        foreach($entry in $files.GetEnumerator()){
            $level=if($entry.Key.EndsWith('.apk')){[IO.Compression.CompressionLevel]::NoCompression}else{[IO.Compression.CompressionLevel]::Optimal}
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$entry.Value,$entry.Key,$level)
        }
    }finally{$zip.Dispose()}
}finally{$stream.Dispose()}
$check=[IO.Compression.ZipFile]::OpenRead($zipPath)
try{
    if($check.Entries.Count -ne $files.Count){throw 'Release file count does not match'}
    foreach($entry in $check.Entries){
        $stream=$entry.Open()
        try{
            if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $files[$entry.FullName]).Hash){
                throw "Unexpected content for $($entry.FullName)"
            }
        }finally{$stream.Dispose()}
    }
    "Verified $($files.Count) files in $zipPath"
}finally{$check.Dispose()}
