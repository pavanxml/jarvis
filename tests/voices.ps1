$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Speech
$format=[System.Speech.AudioFormat.SpeechAudioFormatInfo]::new(16000,[System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen,[System.Speech.AudioFormat.AudioChannel]::Mono)
foreach($voice in @('Microsoft David Desktop','Microsoft Zira Desktop','Microsoft Ravi','Microsoft Heera')){
    $synth=[System.Speech.Synthesis.SpeechSynthesizer]::new()
    $synth.SelectVoice($voice)
    $i=0
    foreach($phrase in @('Hey Jarvis','Hey Jarvis, open YouTube','Hey','Jarvis','Open Google','Hey John','Hello everyone, what time is it?','Can you call me later?')){
        $i++
        $synth.SetOutputToWaveFile("$PWD\checks\$($voice.Split(' ')[1])-$i.wav",$format)
        $synth.Speak($phrase);$synth.SetOutputToNull()
    }
    $synth.Dispose()
}
python tests/wake-audio.py
