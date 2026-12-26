; GeneralPack fixture: intentionally broken script (missing file reference).
; Used to capture makensis failure output for the output parser tests.
Unicode true

Name "GeneralPackBroken"
OutFile "sample-fail-setup.exe"
InstallDir "$PROGRAMFILES64\GeneralPackBroken"

Section "Install"
  File "data\does-not-exist.dll"
SectionEnd
