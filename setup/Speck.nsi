; NSIS supplies the self-extracting package and a self-removing uninstaller.
; Both paths use the same interactive, per-user WinForms UI.
Unicode true
!include "x64.nsh"
!include "LogicLib.nsh"
!ifndef BIN
  !define BIN "..\app\bin"
!endif
Name "Speck"
OutFile "${BIN}\SpeckSetup.exe"
RequestExecutionLevel user
ManifestDPIAware true
Icon "..\app\Speck.ico"
UninstallIcon "..\app\Speck.ico"
VIProductVersion "1.4.0.0"
VIAddVersionKey "ProductName" "Speck"
VIAddVersionKey "ProductVersion" "1.4.0"
VIAddVersionKey "FileDescription" "Speck Setup"
VIAddVersionKey "FileVersion" "1.4.0.0"
VIAddVersionKey "LegalCopyright" "Speck contributors"
SetCompressor /SOLID lzma
SilentInstall silent
SilentUnInstall silent
AutoCloseWindow true

!macro Ready
  ${Unless} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "Speck requires Windows 11 x64."
    SetErrorLevel 1
    Quit
  ${EndUnless}
  InitPluginsDir
  SetOutPath "$PLUGINSDIR"
  File "${BIN}\SetupUI.exe"
!macroend

!macro RunUI ARGUMENTS
  IfErrors failed
  ExecWait '"$PLUGINSDIR\SetupUI.exe" ${ARGUMENTS}' $0
  IfErrors failed
  SetErrorLevel $0
  Goto done
failed:
  MessageBox MB_OK|MB_ICONSTOP "Speck Setup couldn't start. Check your temporary folder and .NET Framework 4.8."
  SetErrorLevel 1
done:
  SetOutPath "$TEMP"
!macroend

Section
  !insertmacro Ready
  File "${BIN}\Speck.exe"
  WriteUninstaller "$PLUGINSDIR\Uninstall.exe"
  !insertmacro RunUI ""
SectionEnd

Section "Uninstall"
  !insertmacro Ready
  !insertmacro RunUI "/uninstall"
SectionEnd
