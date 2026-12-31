<#
  Takes screenshots of MFR TweakSafe for the README and for UX review.
  Used by the "screenshots" GitHub Actions job. It only clicks "Select recommended"
  and opens the review window; it never clicks Apply, so nothing is written to the registry.

  Usage: ./capture.ps1 -Exe path\to\MFRTweakSafe.exe -Out screenshots -Language en
#>
param(
    [Parameter(Mandatory)] [string] $Exe,
    [string] $Out = "screenshots",
    [string] $Language = "en"
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms

New-Item -ItemType Directory -Force -Path $Out | Out-Null
$settingsDir = Join-Path $env:LOCALAPPDATA "MFR TweakSafe"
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

function Find-OtherWindow([int] $processId, [int] $timeoutSec = 20) {
    # Any top-level window of the app other than the main one (dialogs).
    $deadline = (Get-Date).AddSeconds($timeoutSec)
    while ((Get-Date) -lt $deadline) {
        $cond = New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $processId)
        foreach ($w in $AE::RootElement.FindAll($TS::Children, $cond)) {
            if ($w.Current.Name -ne "MFR TweakSafe" -or $w.Current.ClassName -eq "#32770") { return $w }
        }
        # Owned dialogs can also appear as children of the main window.
        foreach ($w in $script:win.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)))) {
            return $w
        }
        Start-Sleep -Milliseconds 300
    }
    return $null
}

function Shot-Screen([string] $name) {
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = New-Object System.Drawing.Bitmap($b.Width, $b.Height)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen(0, 0, 0, 0, $bmp.Size)
    $bmp.Save((Join-Path $Out "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Host "Saved $name.png (full screen)"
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
    $script:win = Find-Window "MFR TweakSafe"
    $win = $script:win
    $win.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState("Normal")
    Shot $win "01-welcome"

    Select-Item $win $strings.'category.privacy'
    Shot $win "02-privacy"

    Select-Item $win $strings.'category.taskbar'
    Shot $win "03-taskbar"

    Select-Item $win $strings.'category.gaming'
    Shot $win "03b-gaming-moderate"

    Select-Item $win $strings.'nav.all'
    Invoke-Button $win $strings.'action.selectRecommended'
    Shot $win "04-recommended-selected"

    # Invoke from a background job: a button that opens a modal dialog can block UI Automation.
    $reviewButton = Find-ByName $win $strings.'pending.review'
    $rect = $reviewButton.Current.BoundingRectangle
    [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point([int]($rect.X + $rect.Width / 2), [int]($rect.Y + $rect.Height / 2))
    Add-Type -Namespace Native -Name Mouse -MemberDefinition '[DllImport("user32.dll")] public static extern void mouse_event(int f, int x, int y, int d, int e);'
    [Native.Mouse]::mouse_event(0x02, 0, 0, 0, 0); [Native.Mouse]::mouse_event(0x04, 0, 0, 0, 0)
    $review = Find-OtherWindow $proc.Id
    if ($review) {
        Shot $review "05-review"
        [System.Windows.Forms.SendKeys]::SendWait("{ESC}")
    } else {
        Write-Warning "Review window not found"
        Shot-Screen "05-review-missing"
    }

    Invoke-Button $win $strings.'pending.discard'
    Select-Item $win $strings.'nav.history'
    Shot $win "06-history"

    Select-Item $win $strings.'nav.about'
    Shot $win "07-about"
}
catch {
    Write-Warning $_
    Shot-Screen "99-error"
}
finally {
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
}
