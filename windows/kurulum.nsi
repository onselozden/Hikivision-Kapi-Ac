; Kapı Aç — kurulum (İleri → Son)
Unicode true
!include "MUI2.nsh"

!define AD "Kapı Aç"
!define EXE "KapiAc.exe"
!define SURUM "1.1"
!define KALDIR "Software\Microsoft\Windows\CurrentVersion\Uninstall\KapiAc"

Name "${AD}"
OutFile "..\cikti\KapiAc-Kurulum.exe"
InstallDir "$PROGRAMFILES64\${AD}"
InstallDirRegKey HKLM "${KALDIR}" "InstallLocation"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
BrandingText "Hazırlayan: Önsel Özden"

VIProductVersion "1.1.0.0"
VIAddVersionKey /LANG=1055 "ProductName" "${AD}"
VIAddVersionKey /LANG=1055 "FileDescription" "${AD} Kurulum"
VIAddVersionKey /LANG=1055 "CompanyName" "Önsel Özden"
VIAddVersionKey /LANG=1055 "LegalCopyright" "Hazırlayan: Önsel Özden"
VIAddVersionKey /LANG=1055 "FileVersion" "${SURUM}"
VIAddVersionKey /LANG=1055 "ProductVersion" "${SURUM}"

!define MUI_ICON "assets\logo.ico"
!define MUI_UNICON "assets\logo.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_PARAMETERS "/tepsi"
!define MUI_FINISHPAGE_RUN_TEXT "Kapı Aç'ı başlat (saatin yanında açılır)"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Turkish"

Section "Kur"
  ; Açıksa kapat (güncelleme için)
  nsExec::Exec 'taskkill /f /im ${EXE}'
  Sleep 500
  SetOutPath "$INSTDIR"
  File "..\cikti\${EXE}"
  WriteUninstaller "$INSTDIR\Kaldir.exe"

  ; Başlat menüsü
  SetShellVarContext all
  CreateShortCut "$SMPROGRAMS\${AD}.lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0

  ; Windows ile birlikte saatin yanında başlasın
  SetShellVarContext current
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "KapiAc" '"$INSTDIR\${EXE}" /tepsi'

  ; Programlar ve Özellikler
  WriteRegStr HKLM "${KALDIR}" "DisplayName" "${AD}"
  WriteRegStr HKLM "${KALDIR}" "DisplayVersion" "${SURUM}"
  WriteRegStr HKLM "${KALDIR}" "Publisher" "Önsel Özden"
  WriteRegStr HKLM "${KALDIR}" "DisplayIcon" "$INSTDIR\${EXE}"
  WriteRegStr HKLM "${KALDIR}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${KALDIR}" "UninstallString" '"$INSTDIR\Kaldir.exe"'
  WriteRegDWORD HKLM "${KALDIR}" "NoModify" 1
  WriteRegDWORD HKLM "${KALDIR}" "NoRepair" 1
SectionEnd

Section "Uninstall"
  nsExec::Exec 'taskkill /f /im ${EXE}'
  Sleep 500
  Delete "$INSTDIR\${EXE}"
  Delete "$INSTDIR\Kaldir.exe"
  RMDir "$INSTDIR"
  SetShellVarContext all
  Delete "$SMPROGRAMS\${AD}.lnk"
  SetShellVarContext current
  Delete "$DESKTOP\Kapıyı Aç.lnk"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "KapiAc"
  DeleteRegKey HKLM "${KALDIR}"
SectionEnd
