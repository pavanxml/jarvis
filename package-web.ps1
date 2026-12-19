# Publish the browser app only. Keep Android binaries out of the site during review.
$ErrorActionPreference='Stop'
$public=Join-Path $PSScriptRoot 'public'
$output=(New-Item -ItemType Directory -Force -Path "$PSScriptRoot\..\outputs").FullName
$files=@{}
foreach($f in Get-ChildItem -LiteralPath $public -File){
    if($f.Name -ne '_headers' -and $f.Extension -notin '.js','.css','.png','.html','.woff2','.txt','.webmanifest','.xml'){
        throw "Unexpected file in public directory: $($f.Name)"
    }
    $files[$f.Name]=$f.FullName
}

$zipPath="$output\JARVIS-web-1.4.5.zip"
$stream=[IO.File]::Create($zipPath)
try{
    $zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
    try{
        foreach($entry in $files.GetEnumerator()){
            $level=[IO.Compression.CompressionLevel]::Optimal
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
