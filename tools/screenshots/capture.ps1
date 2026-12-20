<#
  Takes screenshots of MF TweakSafe for the README and for UX review.
  Used by the "screenshots" GitHub Actions job. It only clicks "Select recommended"
  and opens the review window; it never clicks Apply, so nothing is written to the registry.

  Usage: ./capture.ps1 -Exe path\to\MFTweakSafe.exe -Out screenshots -Language en
#>
param(
    [Parameter(Mandatory)] [string] $Exe,
    [string] $Out = "screenshots",
    [string] $Language = "en"
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms

New-Item -ItemType Directory -Force -Path $Out | Out-Null
$settingsDir = Join-Path $env:LOCALAPPDATA "MF TweakSafe"
New-Item -ItemType Directory -Force -Path $settingsDir | Out-Null
# FirstRunDone=false so the welcome banner is visible in the first shot.
@{ Language = $Language; SafeOnly = $false; CreateRestorePoint = $true; FirstRunDone = $false } |
    ConvertTo-Json | Set-Content -Encoding UTF8 (Join-Path $settingsDir "settings.json")

$AE = [System.Windows.Automation.AutomationElement]
$TS = [System.Windows.Automation.TreeScope]

function Find-Window([string] $title, [int] $timeoutSec = 30) {
    $deadline = (Get-Date).AddSeconds($timeoutSec)
    while ((Get-Date) -lt $deadline) {
        $cond = New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $title)
        $w = $AE::RootElement.FindFirst($TS::Children, $cond)
        if ($w) { return $w }
        Start-Sleep -Milliseconds 300
    }
    throw "Window '$title' not found"
}

function Shot([System.Windows.Automation.AutomationElement] $el, [string] $name) {
    Start-Sleep -Milliseconds 900
    $r = $el.Current.BoundingRectangle
    $bmp = New-Object System.Drawing.Bitmap([int]$r.Width, [int]$r.Height)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen([int]$r.X, [int]$r.Y, 0, 0, $bmp.Size)
    $bmp.Save((Join-Path $Out "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Host "Saved $name.png"
}

function Find-ByName($root, [string] $name) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $name)
    $root.FindFirst($TS::Descendants, $cond)
}

function Select-Item($root, [string] $name) {
    # The name is on the item's inner grid; walk up to the ListBoxItem.
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $name)
    $walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
    foreach ($el in $root.FindAll($TS::Descendants, $cond)) {
        $item = $el
        while ($item -and $item.Current.ControlType -ne [System.Windows.Automation.ControlType]::ListItem) {
            $item = $walker.GetParent($item)
        }
        if ($item) {
            $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
            return
        }
    }
    Write-Warning "No list item named '$name'"
}

function Invoke-Button($root, [string] $name) {
    $b = Find-ByName $root $name
    if (-not $b) { Write-Warning "No button named '$name'"; return }
    $b.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

$strings = Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot "..\..\src\TweakSafe.Core\Localization\$Language.json") | ConvertFrom-Json

$proc = Start-Process -FilePath $Exe -PassThru
try {
    $win = Find-Window "MF TweakSafe"
    $win.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState("Normal")
    Shot $win "01-welcome"

    Select-Item $win $strings.'category.privacy'
    Shot $win "02-privacy"

    Select-Item $win $strings.'category.taskbar'
    Shot $win "03-taskbar"

    Select-Item $win $strings.'nav.all'
    Invoke-Button $win $strings.'action.selectRecommended'
    Shot $win "04-recommended-selected"

    Invoke-Button $win $strings.'pending.review'
    $review = Find-Window $strings.'review.title' 15
    Shot $review "05-review"
    $review.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()

    Invoke-Button $win $strings.'pending.discard'
    Select-Item $win $strings.'nav.history'
    Shot $win "06-history"

    Select-Item $win $strings.'nav.about'
    Shot $win "07-about"
}
finally {
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
}
