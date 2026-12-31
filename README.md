# Roblox 점프와 가림막

[내 컴퓨터에 맞는 버전 받기](https://youngsikmoon.github.io/roblox-jump-blind/)

다운로드 페이지는 브라우저가 실행 중인 운영체제를 확인해 알맞은 파일을 먼저 표시합니다. 다른 컴퓨터에 설치할 파일도 직접 선택할 수 있습니다.

| 운영체제 | 다운로드 | 실행 방법 |
|---|---|---|
| Windows 10·11 | [RobloxTools.exe](https://github.com/YoungsikMoon/roblox-jump-blind/releases/latest/download/RobloxTools.exe) | 이전 버전을 트레이에서 종료하고 새 EXE를 실행하세요. |
| macOS 12 이상 | [RobloxTools-macOS.zip](https://github.com/YoungsikMoon/roblox-jump-blind/releases/latest/download/RobloxTools-macOS.zip) | ZIP을 풀고 RobloxTools.app을 응용 프로그램 폴더에 옮겨 실행하세요. Apple Silicon과 Intel 모두 같은 앱을 사용합니다. |

Mac용 앱은 임시 서명을 사용하며 Apple 공증을 받지 않았습니다. 실행이 차단되면 [Apple 안내](https://support.apple.com/ko-kr/102445)에서 출처와 열기 절차를 확인하세요. 자동 점프를 처음 켜면 손쉬운 사용 권한을 요청합니다. 시스템 설정 → 개인정보 보호 및 보안 → 손쉬운 사용에서 RobloxTools를 허용한 뒤 자동 점프를 다시 켜세요. macOS 12에서는 시스템 환경설정 → 보안 및 개인 정보 보호 → 개인 정보 보호에서 설정합니다.

## 사용법

1. 게임에 입장하고 자동 점프를 켜세요. Roblox를 맨 앞으로 가져와 게임 화면을 클릭하고 캐릭터가 실제로 점프하는지 확인하세요. 다른 창을 선택하면 입력이 멈춥니다.
2. 가림막 왼쪽 위 원을 끌어 위치를 옮기고 오른쪽 아래 빗금으로 크기를 조절하세요. 조절 모드를 끄면 손잡이가 숨겨집니다.
3. 창을 숨긴 뒤 Windows에서는 Alt+Tab, Mac에서는 Command+Tab으로 Roblox를 선택하세요. Windows 트레이 아이콘을 더블클릭하거나 Mac 메뉴 막대에서 창 열기를 선택하면 제어 창이 열립니다.

새 버전이 있으면 알림이나 메뉴에서 [최신 릴리즈](https://github.com/YoungsikMoon/roblox-jump-blind/releases/latest)를 열 수 있습니다.

## 빌드

64비트 Windows에서는 PowerShell로 `./build-roblox-tools.ps1`을 실행하면 `RobloxTools.exe`가 생성됩니다. macOS에서 Xcode 명령줄 도구를 설치한 뒤 `bash macos/build.sh`를 실행하면 Apple Silicon과 Intel용 실행 파일을 묶은 `RobloxTools-macOS.zip`이 생성됩니다. GitHub Actions에서도 Mac 빌드를 실행합니다.
