# 학년 통합 관리 위젯 (윈도우 프로그램) 소스

사이트의 페이지를 바탕화면의 작은 창(위젯)으로 띄우는 윈도우 프로그램입니다.
완성된 설치 파일은 `../download/GradeWidgets.exe` 이고, 사이트의 **바탕화면 위젯** 메뉴에서 받을 수 있어요.
**사이트만 쓰는 분은 이 폴더를 고칠 필요가 없어요.**

- .NET Framework 4.8 + Microsoft Edge WebView2 (윈도우 10·11에 기본 포함) → 따로 깔 것 없이 exe 하나(약 1.7MB)
- 설치 위치: `%LOCALAPPDATA%\GradePlannerWidgets` (관리자 권한 필요 없음), 설정: 그 폴더의 `settings.json`
- 사이트의 [위젯 추가하기] 단추는 `gpwidget://add?site=<사이트 주소>&page=<페이지>` 주소로 이 프로그램을 부릅니다.
- 위젯 창은 `<사이트>/index.html?w=1#/<페이지>` 를 엽니다(메뉴줄 없는 위젯 모드).

## 다시 빌드하기 (고칠 때만)
.NET SDK 8 이상이 있으면 윈도우·리눅스·맥 어디서나:
```
dotnet build -c Release
```
결과 `bin/Release/net48/GradeWidgets.exe` 하나만 `../download/GradeWidgets.exe` 로 복사하면 됩니다(WebView2 DLL은 exe 안에 들어 있음).
버전을 올리려면 `GradeWidgets.csproj` 의 `<Version>` 을 바꾸세요.
