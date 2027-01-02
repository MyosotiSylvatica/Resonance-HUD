param([Parameter(Mandatory)][string]$Cecil)
$ErrorActionPreference="Stop"
Add-Type -Path $Cecil
$a=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$PSScriptRoot/bin/ResonanceHUD.dll")
try {
    $m=$a.MainModule
    $m.AssemblyReferences | Where-Object Name -NotMatch 'UnityEngine' | Format-Table Name,Version
    if($m.AssemblyReferences.Name -match '^spt-|Il2Cpp'){throw 'Unexpected dependency'}
    $attr=$m.GetType('ResonanceHUD.Plugin').CustomAttributes | Where-Object {$_.AttributeType.Name -eq 'BepInDependency'}
    if(($attr.ConstructorArguments.Value -join '/') -ne 'com.SPT.core/4.1.5'){throw 'Bad SPT dependency'}
    $hooks=@($m.GetType('ResonanceHUD.Hud').NestedTypes | Where-Object {$_.BaseType.Name -eq 'LegacyHook'})
    if($hooks.Count -ne 25){throw 'Missing hooks'}
    $methods=0
    foreach($hook in $hooks){
        $handlers=@($hook.Methods|Where-Object {$_.Name -in 'Prefix','Postfix' -and $_.IsStatic})
        if(!$handlers.Count -or $hook.Methods.Name -notcontains 'GetTargetMethod'){throw $hook.Name}
        $methods+=$handlers.Count
    }
    if($methods -ne 27){throw 'Unexpected callback count'}
    "Verified 25 hooks / 27 handlers / com.SPT.core >= 4.1.5"
} finally {$a.Dispose()}
