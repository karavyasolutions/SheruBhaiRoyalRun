# Speaks every line of Audio/Voice/lines.txt with the Indian English voice built into Windows, then ffmpeg turns it into Sheru's deep voice.
param([string]$Out, [string]$Tmp)
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Media.SpeechSynthesis.SpeechSynthesizer, Windows.Media, ContentType = WindowsRuntime]
$null = [Windows.Storage.Streams.DataReader, Windows.Storage.Streams, ContentType = WindowsRuntime]
$asTask = ([System.WindowsRuntimeSystemExtensions].GetMethods() | ? { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
function Wait-Op($op, $type) { $t = $asTask.MakeGenericMethod($type).Invoke($null, @($op)); $t.Wait(); $t.Result }
$syn = New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer
$syn.Voice = [Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices | ? { $_.DisplayName -like '*Ravi*' } | Select-Object -First 1
# Hindi words spelled so an English reader says them right.
$say = @{ main='mey'; hai='hay'; mat='mutt'; karo='curro'; bas='buss'; aur='or'; toh='toe'; hi='hee'; bhi='bhee'; ki='key'; pucho='poocho'; kar='cur'; do='doe'; nahi='nuhee'; chahiye='chaahiyay'; mera='mayraa'; mere='mayray'; meri='mayree'; se='say'; bichao='bichhaao'; raha='ruhaa'; rahi='ruhee'; khareed='khureed'; liya='leeyaa'; ab='ub'; baari='baaree'; kaafi='kaafee'; nikla='niklaa'; rukna='rooknaa'; mana='munaa'; sher='share'; kabhi='kubhee'; thakta='thucktaa'; tez='tayz'; peeche='peechay'; dekhna='daykhnaa'; dekha='daykhaa'; itna='itnaa'; arey='array'; re='ray'; kharab='khuraab'; diya='deeyaa'; kaun='cone'; chinta='chintaa'; phir='fir'; lenge='layngay'; haara='haaraa'; badal='buddle'; ek='ake'; chalo='chullo'; naya='nuyaa'; woh='woe'; par='purr'; aa='aah'; gaya='guyaa'; chai='chaay'; sheher='shehhar'; paisa='paisaa'; udaao='oodaao'; sheru='shayroo' }
$i = 0
Get-Content "$Out/lines.txt" | ? { $_ } | % {
  $i++; $text = $_.Split('|')[1]
  $spoken = [regex]::Replace($text, "[A-Za-z]+", { param($m) $w = $m.Value.ToLower(); if ($say.ContainsKey($w)) { $say[$w] } else { $m.Value } })
  $ssml = "<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='en-IN'><prosody rate='-6%' pitch='-8%'>$spoken</prosody></speak>"
  $st = Wait-Op ($syn.SynthesizeSsmlToStreamAsync($ssml)) ([Windows.Media.SpeechSynthesis.SpeechSynthesisStream])
  $rd = New-Object Windows.Storage.Streams.DataReader($st.GetInputStreamAt(0)); $null = Wait-Op ($rd.LoadAsync([uint32]$st.Size)) ([uint32])
  $b = New-Object byte[] $st.Size; $rd.ReadBytes($b); $raw = "$Tmp/raw_{0:00}.wav" -f $i; [IO.File]::WriteAllBytes($raw, $b)
  $fx = 'aresample=44100,silenceremove=start_periods=1:start_threshold=-45dB,areverse,silenceremove=start_periods=1:start_threshold=-45dB,areverse,rubberband=pitch=0.80:formant=shifted,highpass=f=70,equalizer=f=140:t=q:w=1:g=4,equalizer=f=3000:t=q:w=1:g=4,acompressor=threshold=-20dB:ratio=4:attack=5:release=120:makeup=3,apad=pad_dur=0.25,aecho=0.9:0.5:38|61:0.16|0.1,loudnorm=I=-15:TP=-1.5:LRA=7,aresample=32000'
  & ffmpeg -v error -y -i $raw -af $fx -ac 1 ("$Out/Voice_{0:00}.wav" -f $i)
}
"$i lines, voice: $($syn.Voice.DisplayName)"
