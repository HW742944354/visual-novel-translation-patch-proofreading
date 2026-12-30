param(
 [Parameter(Mandatory)][string]$Patch,
 [Parameter(Mandatory)][string]$Report,
 [string[]]$Families=@('Yu Gothic','MS Gothic','Meiryo','Microsoft YaHei','SimSun','Noto Sans SC')
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Web.Extensions,PresentationCore,WindowsBase
$json=New-Object System.Web.Script.Serialization.JavaScriptSerializer
$json.MaxJsonLength=[int]::MaxValue
$files=$json.DeserializeObject([IO.File]::ReadAllText($Patch))
$all=[Collections.Generic.HashSet[int]]::new()
foreach($item in $files){
 foreach($s in $item.Lines.Values){
  for($i=0;$i -lt $s.Length;$i++){
   $code=[char]::ConvertToUtf32($s,$i)
   if($code -gt 65535){$i++}
   if($code -gt 32){[void]$all.Add($code)}
  }
 }
}
$available=[Windows.Media.Fonts]::SystemFontFamilies
$combined=[Collections.Generic.HashSet[int]]::new($all)
$results=@(foreach($name in $Families){
 $family=$available|Where-Object {$_.FamilyNames.Values -contains $name}|Select-Object -First 1
 if(!$family){continue}
 $type=[Windows.Media.Typeface]::new($family,[Windows.FontStyles]::Normal,[Windows.FontWeights]::Normal,[Windows.FontStretches]::Normal)
 $glyph=$null
 if(!$type.TryGetGlyphTypeface([ref]$glyph)){continue}
 $missing=[Collections.Generic.List[int]]::new()
 foreach($c in $all){
  if(!$glyph.CharacterToGlyphMap.ContainsKey($c) -or !$glyph.CharacterToGlyphMap[$c]){$missing.Add($c)}
  else{[void]$combined.Remove($c)}
 }
 [pscustomobject]@{family=$name;missing=$missing.Count;codes=@($missing|Sort-Object|ForEach-Object {'U+{0:X4}' -f $_})}
})
if(!$results.Count){throw 'No matching system fonts'}
$data=[pscustomobject]@{unique=$all.Count;fonts=$results;combinedMissing=$combined.Count;runtimeTested=$false}
$data|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $Report -Encoding UTF8
$results|Select-Object family,missing
"Unique $($all.Count); combined missing $($combined.Count)"
