Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "FileFunc.nsh"
!define VER "0.5.6"
!define UN "Software\Microsoft\Windows\CurrentVersion\Uninstall\AiDeck"
Name "AiDeck"
OutFile "dist/AiDeck-Setup.exe"
RequestExecutionLevel user
SetCompressor /SOLID lzma
InstallDirRegKey HKCU "Software\AiDeck" "InstallDir"
!define MUI_ICON "src/icon.ico"
!define MUI_UNICON "src/icon.ico"
!define MUI_FINISHPAGE_RUN "$INSTDIR\AiDeck.exe"
!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipDir
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"
VIProductVersion "0.5.6.0"
VIAddVersionKey /LANG=${LANG_SIMPCHINESE} "ProductName" "AiDeck"
VIAddVersionKey /LANG=${LANG_SIMPCHINESE} "FileDescription" "AiDeck 安装程序"
VIAddVersionKey /LANG=${LANG_SIMPCHINESE} "FileVersion" "${VER}"
VIAddVersionKey /LANG=${LANG_SIMPCHINESE} "LegalCopyright" "MIT License"

; 已经装过：直接更新到原位置
Function SkipDir
  IfFileExists "$INSTDIR\AiDeck.exe" 0 +2
  Abort
FunctionEnd

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "AiDeck 需要 64 位的 Windows 10 或 11。$\r$\nAiDeck needs 64-bit Windows 10 or 11." /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
  ; 需要系统自带的 .NET Framework 4.8（Windows 10 1903 起自带）
  SetRegView 64
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  SetRegView 32
  ${If} $0 < 528040
    MessageBox MB_OKCANCEL|MB_ICONEXCLAMATION "这台电脑缺少 .NET Framework 4.8。点“确定”打开微软官网下载，装好后再安装 AiDeck。$\r$\n.NET Framework 4.8 is missing. Click OK to get it from Microsoft, then install AiDeck again." /SD IDCANCEL IDCANCEL +2
    ExecShell "open" "https://dotnet.microsoft.com/download/dotnet-framework/net48"
    SetErrorLevel 4
    Abort
  ${EndIf}
  ${If} $INSTDIR == ""
    ; 默认装 F 盘；没有 F 盘（或 F 是光驱）时装到用户目录
    System::Call 'kernel32::GetDriveType(t "F:\") i .r0'
    ${If} $0 == 3
      StrCpy $INSTDIR "F:\AiDeck"
    ${Else}
      StrCpy $INSTDIR "$LOCALAPPDATA\Programs\AiDeck"
    ${EndIf}
  ${EndIf}
FunctionEnd

Section
  Call CloseRunning
  SetOutPath "$INSTDIR"
  File build/AiDeck.exe
  File build/AiDeck.exe.config
  File build/Microsoft.Web.WebView2.Core.dll
  File build/Microsoft.Web.WebView2.WinForms.dll
  File build/WebView2Loader.dll
  File LICENSE
  File THIRD-PARTY-NOTICES.txt
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortCut "$DESKTOP\AiDeck.lnk" "$INSTDIR\AiDeck.exe"
  CreateShortCut "$SMPROGRAMS\AiDeck.lnk" "$INSTDIR\AiDeck.exe"
  WriteRegStr HKCU "Software\AiDeck" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "${UN}" "DisplayName" "AiDeck"
  WriteRegStr HKCU "${UN}" "DisplayVersion" "${VER}"
  WriteRegStr HKCU "${UN}" "DisplayIcon" "$INSTDIR\AiDeck.exe"
  WriteRegStr HKCU "${UN}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${UN}" "NoModify" 1
  WriteRegDWORD HKCU "${UN}" "NoRepair" 1
  ; AiDeck 自己更新时带 /RESTART：装好后重新打开
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/RESTART" $R1
  ${IfNot} ${Errors}
    Exec '"$INSTDIR\AiDeck.exe"'
  ${EndIf}
SectionEnd

!macro CloseRunningFn un
Function ${un}CloseRunning
  StrCpy $2 0
  again:
  IfFileExists "$INSTDIR\AiDeck.exe" 0 done
  ClearErrors
  FileOpen $1 "$INSTDIR\AiDeck.exe" a
  IfErrors 0 free
  ; 先请正在运行的 AiDeck 自己关闭（它会把收进来的窗口放回桌面）
  ${If} $2 < 12
    ${If} $2 == 0
      ExecWait '"$INSTDIR\AiDeck.exe" --quit'
    ${EndIf}
    IntOp $2 $2 + 1
    Sleep 500
    Goto again
  ${EndIf}
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "请先关闭 AiDeck，再点重试。" /SD IDCANCEL IDRETRY again
  SetErrorLevel 5
  Abort
  free:
  FileClose $1
  done:
FunctionEnd
!macroend
!insertmacro CloseRunningFn ""
!insertmacro CloseRunningFn "un."

Section "Uninstall"
  Call un.CloseRunning
  ; 只删自己装的文件，不碰文件夹里的其他东西；登录数据保留
  Delete "$INSTDIR\AiDeck.exe"
  Delete "$INSTDIR\AiDeck.exe.config"
  Delete "$INSTDIR\Microsoft.Web.WebView2.Core.dll"
  Delete "$INSTDIR\Microsoft.Web.WebView2.WinForms.dll"
  Delete "$INSTDIR\WebView2Loader.dll"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\THIRD-PARTY-NOTICES.txt"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$DESKTOP\AiDeck.lnk"
  Delete "$SMPROGRAMS\AiDeck.lnk"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "AiDeck"
  DeleteRegKey HKCU "${UN}"
  DeleteRegKey HKCU "Software\AiDeck"
SectionEnd
