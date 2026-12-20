# Fake laptop screen (testing the brightness flyout on a desktop)

A desktop has no built-in screen, so Windows never offers the WMI brightness control a laptop has.
A fake-laptop build answers those WMI questions itself: the main monitor plays the laptop screen,
and no monitor answers DDC/CI (a laptop with nothing plugged in). The code is compiled in only with
`/p:FakeLaptop=true` (`#if FAKE_LAPTOP`), runs only under the Dev identity, and does nothing
until `fake-laptop.txt` exists in the Dev package's LocalState.

```powershell
# 1. Build and install the fake-laptop dev build
./tools/dev-install.ps1 -FakeLaptop -NoLaunch

# 2. Pick the laptop to fake (read when Flylet starts)
./tools/fake-laptop.ps1 -Settings 'levels=0,10,20,30,40,50,60,70,80,90,100','brightness=40','wmiDelaySeconds=20','internal=false'

# 3. Start Flylet (Dev), then "press" the brightness key, check the slider, look at the screen
./tools/fake-laptop.ps1 -PressKey -ReadSlider -Capture flyout.png -ShowLog
./tools/fake-laptop.ps1 -SetSlider 70 -ShowLog

# 4. Back to normal
./tools/fake-laptop.ps1 -Off
./tools/dev-install.ps1
```

Settings (all optional): `levels` = the percentages the screen accepts (default every 0-100),
`brightness` = starting value, `wmiDelaySeconds` = how long WMI has no answer after Flylet starts
(Windows' brightness service late at login), `internal` = whether Windows reports the screen as built in.

Not covered: the real WMI calls (WmiSetBrightness, WmiMonitorBrightnessEvent when the key changes brightness)
and the real key. Those still need a laptop.

If the build fails with PRI210 / 0x800704c8 (resources.pri in use), rename
`Flylet.Package\bin\x64\Release\resources.pri` to anything else and build again.
