param([string]$OutDir = (Join-Path $PSScriptRoot "VoiceSource"))
New-Item -ItemType Directory -Force $OutDir | Out-Null
# Writes the greeting voice lines with Windows' built-in Microsoft Ichiro voice (WinRT OneCore). Run with Windows PowerShell 5.1: powershell -File Tools/tts_voices.ps1
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Media.SpeechSynthesis.SpeechSynthesizer, Windows.Media.SpeechSynthesis, ContentType = WindowsRuntime]
$null = [Windows.Storage.Streams.DataReader, Windows.Storage.Streams, ContentType = WindowsRuntime]
$asTask = ([System.WindowsRuntimeSystemExtensions].GetMethods() | ? { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
function Await($op, [Type]$t) { $task = $asTask.MakeGenericMethod($t).Invoke($null, @($op)); $task.Wait(-1) | Out-Null; $task.Result }
$s = New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer
$s.Voice = [Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices | ? { $_.DisplayName -like '*Ichiro*' } | select -First 1
"voice: " + $s.Voice.DisplayName
$lines = @{ 'osu'='オッ<break time="300ms"/>スッ！'; 'ohayou'='おはようございますっ！'; 'konnichiwa'='こんにちはっ！'; 'konbanwa'='こんばんはっ！'; 'shitsurei'='失礼しますっ！'; 'ichinen'='いちねぇぇん！' }
foreach ($k in $lines.Keys) {
  $ssml = "<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='ja-JP'><prosody rate='" + $(if ($k -eq 'ichinen') {'0.85'} else {'1.15'}) + "' pitch='" + $(if ($k -eq 'ichinen') {'-30%'} else {'+15%'}) + "' volume='x-loud'>" + $lines[$k] + "</prosody></speak>"
  $stream = Await ($s.SynthesizeSsmlToStreamAsync($ssml)) ([Windows.Media.SpeechSynthesis.SpeechSynthesisStream])
  $size = [uint32]$stream.Size
  $reader = New-Object Windows.Storage.Streams.DataReader($stream.GetInputStreamAt(0))
  $n = Await ($reader.LoadAsync($size)) ([uint32])
  $bytes = New-Object byte[] $n; $reader.ReadBytes($bytes)
  [IO.File]::WriteAllBytes((Join-Path $OutDir "$k.wav"), $bytes)
  "$k $n"
}
