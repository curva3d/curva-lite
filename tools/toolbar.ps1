# Writes rhino\CurvaLite\CurvaLite.rui, the file with Curva Lite's toolbars and menu, from rhino\toolbar.
# Rhino loads it by itself, because it has the name of the plug-in and stands beside it.
# The IDs follow from the names in toolbar.json: Rhino keeps what a user changed by ID, so a name in that
# file must stay the same in later versions.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$source = "$root\rhino\toolbar"
$plan = [IO.File]::ReadAllText("$source\toolbar.json") | ConvertFrom-Json
$out = New-Object Text.StringBuilder
$md5 = [Security.Cryptography.MD5]::Create()
# Light colours and what they become on a dark background. An icon has no others.
# Lines, then paper; the three sides of a building part and glass; the three sides of what it belongs to;
# what a button does, the white on top of that, a clash, and a hole.
$dark = @{
    '#2b3040' = '#e6eaf2'; '#ffffff' = '#353d4c'
    '#a9ceff' = '#b9d7ff'; '#5b9dff' = '#6aa6ff'; '#2464e0' = '#3b7bf0'; '#c9f2fb' = '#d5f6fd'
    '#dfe4ec' = '#8f9bb0'; '#bcc5d3' = '#75819a'; '#98a3b5' = '#5b667c'
    '#ff6a1a' = '#ff7a2e'; '#fffffe' = '#fffffe'; '#e5383b' = '#ff5a5c'; '#1b3a80' = '#14295c'
}

function Get-Id([string]$name) { (New-Object Guid (, $md5.ComputeHash([Text.Encoding]::UTF8.GetBytes("curvalite toolbar: $name")))).ToString() }
function Add-Line([int]$depth, [string]$text) { [void]$out.Append('  ' * $depth).Append($text).Append("`r`n") }
function Add-Text([int]$depth, [string]$element, [string]$text) {
    Add-Line $depth "<$element><locale_1033>$([Security.SecurityElement]::Escape($text))</locale_1033></$element>"
}
function Get-Macro([string]$name) {
    if (-not $plan.macros.$name) { throw "toolbar.json uses '$name', which is not one of its macros." }
    Get-Id "macro $name"
}
function Get-Drawing([string]$name) {
    $svg = [xml][IO.File]::ReadAllText("$source\icons\$name.svg")
    if ($svg.svg.viewBox -ne '0 0 24 24') { throw "$name.svg is not drawn on 24 x 24." }
    $svg.svg.InnerXml -replace ' xmlns="[^"]*"', ''
}
function Get-Icon([string]$icon, [bool]$isDark) {
    $parts = $icon.Split('+')
    $inner = Get-Drawing $parts[0]
    # With a mark the object is a little smaller, so that the mark hides less of it.
    if ($parts.Count -gt 1) { $inner = "<g transform=`"scale(0.86)`">$inner</g>" + (Get-Drawing "mark-$($parts[1])") }
    foreach ($colour in [regex]::Matches($inner, '#[0-9a-fA-F]+').Value | Select-Object -Unique) {
        if (-not $dark[$colour]) { throw "$icon has a colour without a dark one: $colour" }
    }
    if ($isDark) { $inner = [regex]::Replace($inner, '#[0-9a-f]{6}', { param($m) $dark[$m.Value] }) }
    "<svg xmlns=`"http://www.w3.org/2000/svg`" viewBox=`"0 0 24 24`">$inner</svg>"
}
# What the right click does on the button of each macro that has one, and what holding it shows.
$rightOf = @{}
$heldOf = @{}
foreach ($bar in @($plan.tabs.PSObject.Properties) + @($plan.rows.PSObject.Properties)) {
    foreach ($button in $bar.Value.buttons) {
        $left, $right = $button.Split('>')[0].Split('/')
        if ($right) { $rightOf[$left] = $right }
        $row = $button.Split('>')[1]
        if ($row) {
            $others = @($plan.rows.$row.buttons | ForEach-Object { $_.Split('/')[0] } | Where-Object { $_ -ne $left } | ForEach-Object { $plan.macros.$_.name })
            $heldOf[$left] = ($others | Select-Object -First 3) -join ', '
            if ($others.Count -gt 3) { $heldOf[$left] += ' and more' }
        }
    }
}
# A button is written as left/right>row, and | is some space.
function Add-Bar([string]$id, $bar) {
    Add-Line 2 "<tool_bar guid=`"$(Get-Id "bar $id")`">"
    Add-Text 3 'text' $bar.name
    $spaces = 0
    foreach ($button in $bar.buttons) {
        if ($button -eq '|') {
            $spaces++
            Add-Line 3 "<tool_bar_item guid=`"$(Get-Id "space $id $spaces")`" button_style=`"spacer`" />"
            continue
        }
        $both, $row = $button.Split('>')
        $left, $right = $both.Split('/')
        Add-Line 3 "<tool_bar_item guid=`"$(Get-Id "button $id $left")`">"
        Add-Line 4 "<left_macro_id>$(Get-Macro $left)</left_macro_id>"
        if ($right) { Add-Line 4 "<right_macro_id>$(Get-Macro $right)</right_macro_id>" }
        if ($row) {
            if (-not $plan.rows.$row) { throw "toolbar.json has no row '$row'." }
            Add-Line 4 "<link style=`"normal`">$(Get-Id "bar $row")</link>"
        }
        Add-Line 3 '</tool_bar_item>'
    }
    Add-Line 2 '</tool_bar>'
}
function Add-Entry([int]$depth, [string]$place, $entry) {
    if ($entry -is [string]) {
        if ($entry -eq '|') { Add-Line $depth "<menu_item guid=`"$(Get-Id "entry $place")`" item_type=`"separator`" />" }
        else { Add-Line $depth "<menu_item guid=`"$(Get-Id "entry $entry")`"><macro_id>$(Get-Macro $entry)</macro_id></menu_item>" }
        return
    }
    Add-Line $depth "<menu guid=`"$(Get-Id "menu $($entry.name)")`">"
    Add-Text ($depth + 1) 'text' $entry.name
    $number = 0
    foreach ($inner in $entry.entries) { $number++; Add-Entry ($depth + 1) "$($entry.name) $number" $inner }
    Add-Line $depth '</menu>'
}

Add-Line 0 '<?xml version="1.0" encoding="utf-8"?>'
Add-Line 0 "<RhinoUI major_ver=`"5`" minor_ver=`"0`" guid=`"$(Get-Id 'file')`" localize=`"False`" default_language_id=`"1033`" dpi_scale=`"100`">"
Add-Line 1 '<menus>'
Add-Entry 2 'main' ([pscustomobject]@{ name = 'Curva Lite'; entries = $plan.menu })
Add-Line 1 '</menus>'
Add-Line 1 '<tool_bar_groups>'
$tabs = @($plan.tabs.PSObject.Properties)
Add-Line 2 ("<tool_bar_group guid=`"$(Get-Id 'group')`" dock_bar_guid32=`"00000000-0000-0000-0000-000000000000`" dock_bar_guid64=`"$(Get-Id 'dock bar')`" " +
    "active_tool_bar_group=`"$(Get-Id "tab $($tabs[0].Name)")`" single_file=`"False`" hide_single_tab=`"False`" point_floating=`"300,200`">")
Add-Text 3 'text' 'Curva Lite'
foreach ($tab in $tabs) {
    Add-Line 3 "<tool_bar_group_item guid=`"$(Get-Id "tab $($tab.Name)")`" major_version=`"1`" minor_version=`"1`">"
    Add-Text 4 'text' $tab.Value.name
    Add-Line 4 "<tool_bar_id>$(Get-Id "bar $($tab.Name)")</tool_bar_id>"
    Add-Line 3 '</tool_bar_group_item>'
}
Add-Line 3 ('<dock_bar_info dpi_scale="100" dock_bar="False" docking="True" horz="False" visible="True" floating="True" mru_float_style="8192" ' +
    'bar_id="59530" mru_width="32767" point_pos="-2,-2" float_point="300,200" rect_mru_dock_pos="0,0,0,0" dock_location_u="59419" dock_location="top" float_size="460,90" />')
Add-Line 2 '</tool_bar_group>'
Add-Line 1 '</tool_bar_groups>'
Add-Line 1 '<tool_bars>'
foreach ($bar in $tabs + @($plan.rows.PSObject.Properties)) { Add-Bar $bar.Name $bar.Value }
Add-Line 1 '</tool_bars>'
Add-Line 1 '<macros>'
$icons = New-Object Collections.Generic.List[string]
foreach ($macro in $plan.macros.PSObject.Properties) {
    $m = $macro.Value
    if (-not $icons.Contains($m.icon)) { $icons.Add($m.icon) }
    Add-Line 2 "<macro_item guid=`"$(Get-Id "macro $($macro.Name)")`" bitmap_id=`"$(Get-Id "icon $($m.icon)")`">"
    Add-Text 3 'text' $m.name
    $right = $rightOf[$macro.Name]
    $held = $heldOf[$macro.Name]
    $tip = if ($right -or $held) { "Left click: $($m.tip)" } else { $m.tip }
    if ($held) { $tip += ". Hold: $held" }
    if ($right) { $tip += ". Right click: $($plan.macros.$right.tip)" }
    Add-Text 3 'tooltip' $tip
    Add-Text 3 'help_text' $m.tip
    Add-Text 3 'button_text' $m.name
    Add-Text 3 'menu_text' $m.name
    Add-Line 3 "<script>! $($m.script)</script>"
    Add-Line 2 '</macro_item>'
}
Add-Line 1 '</macros>'
Add-Line 1 '<icons>'
foreach ($icon in $icons) {
    Add-Line 2 "<icon guid=`"$(Get-Id "icon $icon")`" name=`"$($icon.Replace('+', '-')).svg`">"
    Add-Line 3 "<light>$(Get-Icon $icon $false)</light>"
    Add-Line 3 "<dark>$(Get-Icon $icon $true)</dark>"
    Add-Line 2 '</icon>'
}
Add-Line 1 '</icons>'
Add-Line 0 '</RhinoUI>'
[void][xml]$out.ToString()
$file = "$root\rhino\CurvaLite\CurvaLite.rui"
[IO.File]::WriteAllText($file, $out.ToString(), (New-Object Text.UTF8Encoding $false))
"$file ($($icons.Count) icons)"
