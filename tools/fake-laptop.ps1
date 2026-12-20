<#
.SYNOPSIS
    Drives the fake laptop screen of a dev build made with dev-install.ps1 -FakeLaptop (see fake-laptop.md).

.PARAMETER Settings
    key=value lines for fake-laptop.txt, e.g. 'wmiDelaySeconds=20','internal=false'. Read when Flylet starts.

.PARAMETER Off
    Delete fake-laptop.txt, so the next start behaves like a desktop again.

.PARAMETER PressKey
    Send Flylet the shell message Windows sends when a brightness key is pressed.

.PARAMETER Capture
    Save a real screen capture (CopyFromScreen, not PrintWindow) of the main monitor to this .png path.

.PARAMETER ReadSlider
    Print the flyout's brightness slider (minimum, maximum, value) through UI Automation, or say it's missing.

.PARAMETER SetSlider
    Move the brightness slider to this value through UI Automation, as a drag would.

.PARAMETER ShowLog
    Print fake-laptop.log (what Flylet asked the fake and when).
#>
param(
    [string[]]$Settings,
    [switch]$Off,
    [switch]$PressKey,
    [string]$Capture,
    [switch]$ReadSlider,
    [double]$SetSlider = -1,
    [switch]$ShowLog
)

$ErrorActionPreference = 'Stop'

# The Add-Type code below needs Windows PowerShell 5.1's .NET Framework (System.Drawing, WinForms)
if ($PSVersionTable.PSEdition -eq 'Core') {
    $forward = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $PSCommandPath)
    if ($Settings) { $forward += '-Settings'; $forward += ($Settings -join '|') }
    if ($Off) { $forward += '-Off' }
    if ($PressKey) { $forward += '-PressKey' }
    if ($Capture) { $forward += '-Capture'; $forward += [IO.Path]::GetFullPath($Capture) }
    if ($ReadSlider) { $forward += '-ReadSlider' }
    if ($SetSlider -ge 0) { $forward += '-SetSlider'; $forward += $SetSlider }
    if ($ShowLog) { $forward += '-ShowLog' }
    & powershell.exe @forward
    exit $LASTEXITCODE
}

# -File can't pass an array, so the forwarded settings arrive joined
if ($Settings.Count -eq 1 -and $Settings[0].Contains('|')) { $Settings = $Settings[0] -split '\|' }

$package = Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Packages') -Directory -Filter 'MrzxD.Flylet.Dev_*' | Select-Object -First 1
if (-not $package) { throw 'Flylet (Dev) has never run on this PC. Run tools/dev-install.ps1 -FakeLaptop first.' }
$localState = Join-Path $package.FullName 'LocalState'
$settingsFile = Join-Path $localState 'fake-laptop.txt'
$logFile = Join-Path $localState 'fake-laptop.log'

if ($Off) {
    Remove-Item -LiteralPath $settingsFile, $logFile -ErrorAction SilentlyContinue
}

if ($Settings) {
    New-Item -ItemType Directory -Force $localState | Out-Null
    Set-Content -LiteralPath $settingsFile -Value $Settings -Encoding utf8
    Remove-Item -LiteralPath $logFile -ErrorAction SilentlyContinue
}

if ($PressKey -or $Capture) {
    Add-Type -ReferencedAssemblies System.Drawing, System.Windows.Forms -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class FakeLaptopDriver
{
    delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    // Every window of the process, message-only ones too: the shell hook window isn't known by name
    public static int PressBrightnessKey(int pid)
    {
        var windows = new List<IntPtr>();
        EnumWindows((h, _) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid) windows.Add(h); return true; }, IntPtr.Zero);
        IntPtr child = IntPtr.Zero;
        while ((child = FindWindowEx(new IntPtr(-3), child, null, null)) != IntPtr.Zero)
        {
            uint p; GetWindowThreadProcessId(child, out p);
            if (p == pid) windows.Add(child);
        }

        uint shellHook = RegisterWindowMessage("SHELLHOOK");
        foreach (var h in windows) PostMessage(h, shellHook, new IntPtr(55), IntPtr.Zero);
        return windows.Count;
    }

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    public static void Capture(string path)
    {
        SetProcessDPIAware();   // else a scaled display is captured only in part
        var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
        using (var bmp = new System.Drawing.Bitmap(b.Width, b.Height))
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(b.Left, b.Top, 0, 0, b.Size);
            bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }
    }
}
'@
}

if ($PressKey) {
    $flylet = Get-Process Flylet -ErrorAction SilentlyContinue | Where-Object { $_.Path -like '*Flylet.Package*' } | Select-Object -First 1
    if (-not $flylet) { throw 'Flylet (Dev) is not running.' }
    $count = [FakeLaptopDriver]::PressBrightnessKey($flylet.Id)
    Write-Output "Brightness key sent to $count Flylet window(s)."
}

if ($Capture) {
    Start-Sleep -Milliseconds 700   # let the flyout finish opening
    [FakeLaptopDriver]::Capture([IO.Path]::GetFullPath($Capture))
    Write-Output "Saved $Capture"
}

if ($ReadSlider -or $SetSlider -ge 0) {
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $flylet = Get-Process Flylet -ErrorAction SilentlyContinue | Where-Object { $_.Path -like '*Flylet.Package*' } | Select-Object -First 1
    if (-not $flylet) { throw 'Flylet (Dev) is not running.' }
    $ae = [Windows.Automation.AutomationElement]
    $inFlylet = New-Object Windows.Automation.PropertyCondition($ae::ProcessIdProperty, $flylet.Id)
    $isSlider = New-Object Windows.Automation.PropertyCondition($ae::AutomationIdProperty, 'BrightnessSlider')
    $sliders = foreach ($window in $ae::RootElement.FindAll('Children', $inFlylet)) { $window.FindAll('Descendants', $isSlider) }
    $slider = $sliders | Select-Object -First 1
    if (-not $slider) {
        Write-Output 'Brightness slider: MISSING (no slider in the flyout)'
    }
    else {
        $range = $slider.GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern)
        if ($SetSlider -ge 0) {
            $range.SetValue($SetSlider)
            Start-Sleep -Milliseconds 300
        }
        Write-Output ("Brightness slider: {0} sliders, min {1}, max {2}, value {3}" -f @($sliders).Count,
            $range.Current.Minimum, $range.Current.Maximum, $range.Current.Value)
    }
}

if ($ShowLog) {
    if (Test-Path -LiteralPath $logFile) { Get-Content -LiteralPath $logFile } else { Write-Output '(no fake-laptop.log: the fake is off)' }
}
