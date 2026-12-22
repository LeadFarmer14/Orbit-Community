param([string]$Exe = "$PSScriptRoot\..\dist\Orbit.exe")
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path $Exe).Path)
$type = $assembly.GetType('Orbit', $true)
$flags = [Reflection.BindingFlags]'NonPublic,Static'
$member = [Reflection.BindingFlags]'NonPublic,Instance,Public'
$parse = $type.GetMethod("ParseDeckBackup", $flags)
$read = $type.GetMethod("ReadDeckBackup", $flags)
$write = $type.GetMethod("WriteDeckBackup", $flags)
$known = [string[]]@('Play / pause','Open file or app','Open folder','Website','Run script','Keyboard shortcut','Clock')
function B64([string]$v) { [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($v)) }
function Row([string[]]$fields) { ($fields | ForEach-Object { B64 $_ }) -join '|' }
function Assert($condition,[string]$reason){if(-not $condition){throw $reason}}
function Parse([string[]]$rows) {
  $args = [object[]]::new(2); $args[0]=$rows; $args[1]=$known
  $parse.Invoke($null,$args)
}
function Reject([string[]]$rows,[string]$reason) {
  $failed=$false
  try{$null=Parse $rows}catch{$failed=$true}
  Assert $failed "Accepted $reason"
}
$empty=Row @('','','','','0','0','','','1')
$button=Row @('Open file or app','Example','C:\Example\Missing.exe','C:\Example\Icon.gif','2','18','FF00FF00','Extra','0')
$id=[Guid]::NewGuid()
$rows=[string[]](@('OrbitCommunity Deck 4','1',((B64 'Home')+'|'+$id.ToString('N')),$button)+(@($empty)*23))
$layout=Parse $rows
Assert ($layout.GetType().GetField('Ids',$member).GetValue($layout)[0] -eq $id) 'Page ID changed.'
Assert ($layout.GetType().GetProperty('Filled',$member).GetValue($layout,$null) -eq 1) 'Wrong populated button count.'
$tile=$layout.GetType().GetField('Tiles',$member).GetValue($layout)[0]
Assert ($tile.GetType().GetField('target').GetValue($tile) -eq 'C:\Example\Missing.exe') 'Missing local paths must remain relinkable.'
Assert ($tile.GetType().GetField('fontSize').GetValue($tile) -eq 18) 'Appearance lost.'
Assert ($tile.GetType().GetField('animateGif').GetValue($tile) -eq $false) 'Animation choice lost.'
Reject ([string[]]($rows[0..($rows.Length-2)])) 'truncated backup'
foreach($bad in @('C:\Example\..\Bad.exe','..\Bad.exe','C:Bad.exe','\\server\share\Bad.exe','\\?\C:\Bad.exe','C:\Bad.exe:stream','C:\NUL.exe')){
  $copy=[string[]]$rows.Clone();$copy[3]=Row @('Open file or app','Bad',$bad,'','0','0','','','1')
  Reject $copy ("unsafe path "+$bad)
}
$copy=[string[]]$rows.Clone();$copy[3]=Row @('Website','Bad','file:///C:/bad.exe','','0','0','','','1')
Reject $copy 'unsafe URL'
$copy=[string[]]$rows.Clone();$copy[3]=Row @('Website','Bad','https://user:pass@example.test','','0','0','','','1')
Reject $copy 'credentials-in-URL'
$copy=[string[]]$rows.Clone();$copy[3]=Row @('Unknown command','Bad','','','0','0','','','1')
Reject $copy 'unknown action'
$copy=[string[]]$rows.Clone();$copy[0]='OrbitCommunity Deck 99'
Reject $copy 'unknown version'
$copy=[string[]]$rows.Clone();$copy[3]=Row @('Clock','Bad','','','8','0','','','1')
Reject $copy 'invalid styling'
$copy=[string[]]$rows.Clone();$copy[3]='not valid base64|||'
Reject $copy 'invalid base64'
$copy=[string[]](@('OrbitCommunity Deck 4','2') + $rows[2..26] + $rows[2..26])
Reject $copy 'duplicate page IDs'
foreach($version in @('OrbitCommunity Deck 2','OrbitCommunity Deck 3')){
  $legacy=[string[]](@($version,'1',(B64 'Old'),(Row @('Clock','Clock','',''))) + (@((Row @('','','','')))*23))
  Assert ((Parse $legacy).GetType().GetProperty('Filled',$member).GetValue((Parse $legacy),$null) -eq 1) 'Legacy page lost.'
}
$old=[string[]](@((Row @('Clock','Clock','',''))) + (@((Row @('','','','')))*71))
$migrated=Parse $old
Assert ($migrated.GetType().GetField('Names',$member).GetValue($migrated).Length -eq 1) 'Empty legacy pages retained.'
$folder=Join-Path ([IO.Path]::GetTempPath()) ('orbit-backup-test-'+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($folder)|Out-Null
try{
 $path=Join-Path $folder 'fixture.orbitdeck'
 $writeArgs=[object[]]::new(2);$writeArgs[0]=$path.PSObject.BaseObject;$writeArgs[1]=$rows
 $write.Invoke($null,$writeArgs)
 $loaded=$read.Invoke($null,@($path.PSObject.BaseObject))
 if($loaded -isnot [string[]]){$loaded=$loaded.PSObject.BaseObject}
 Write-Output ("Rows expected: "+$rows.Length+" actual: "+$loaded.Length+" return: "+$loaded.GetType().FullName)
 if($loaded.Length -ne $rows.Length){throw "Unexpected row count."}
 for($i=0;$i -lt $rows.Length;$i++){Assert ($loaded[$i] -ceq $rows[$i]) ("Row "+$i+" differed.")}

 $failed=$false;try{$write.Invoke($null,$writeArgs)}catch{$failed=$true}
 Assert $failed 'Overwrote backup.'
 $second=$read.Invoke($null,@($path.PSObject.BaseObject))
 Assert ($second.Length -eq $rows.Length) 'Existing backup changed row count.'
 for($i=0;$i -lt $rows.Length;$i++){Assert ($second[$i] -ceq $rows[$i]) 'Existing backup changed.'}
 $failed=$false;$writeArgs[0]=(Join-Path $folder 'missing\blocked.orbitdeck').PSObject.BaseObject
 try{$write.Invoke($null,$writeArgs)}catch{$failed=$true}
 Assert $failed 'Unexpectedly wrote inaccessible destination.'
 $large=Join-Path $folder 'oversize.orbitdeck';[IO.File]::WriteAllBytes($large,(New-Object byte[] (4MB+1)))
 $failed=$false;try{$null=$read.Invoke($null,@($large.PSObject.BaseObject))}catch{$failed=$true}
 Assert $failed 'Read oversized backup.'
}finally{Remove-Item $folder -Recurse -Force}
Write-Output 'Deck backup format, migration, validation, bounded read, and atomic new-file write checks passed.'
