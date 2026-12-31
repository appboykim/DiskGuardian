# DiskGuardian

디스크 **상태 진단, 속도 측정, 소거**를 한 화면에서 하는 무설치 Windows 프로그램입니다. 컴퓨터 매장의 입고 검사와 폐기 전 소거용으로 만들었습니다.

![진단 화면](docs/images/main.png)

위 화면의 상태 값은 화면 확인용 예시입니다.

> **개발 중입니다.** 소거는 가짜 디스크로만 시험했고, 실제 디스크와 PE 에서는 아직 시험하지 않았습니다. 지워도 되는 디스크로 먼저 확인하세요.

## 두 가지 파일

| 파일 | 쓰는 곳 | 소거 대상 |
|---|---|---|
| `DiskGuardian.exe` | Windows 10, 11 | Windows 가 깔린 디스크를 뺀 나머지 |
| `DiskGuardian-PE.exe` | Windows PE 로 부팅한 상태 | Windows 가 깔린 디스크 포함. PE 부팅 매체와 프로그램이 있는 디스크는 제외 |

PE용은 .NET Framework 구성 요소(WinPE-NetFx)와 한글 글꼴이 들어 있는 PE 에서 실행됩니다. 보고서는 프로그램 옆 `DiskGuardian-보고서` 폴더에 저장하므로 USB 에 두고 실행하세요.

## 소거 방식

| 방식 | 대상 | PC용 | PE용 |
|---|---|---|---|
| NVMe Sanitize | 지원하는 NVMe SSD | O | O |
| ATA Secure Erase | 지원하는 SATA 디스크 | X (Windows 가 막음) | O |
| 전체 덮어쓰기 1회, 3회 | 모든 디스크 | O | O |

- 덮어쓰기는 SSD 의 예비 영역에 닿지 않습니다. 보고서에도 그렇게 적습니다.
- 소거 뒤에는 표본을 읽어 확인합니다. 문제가 있으면 "완료" 대신 "불완전"으로 기록합니다.
- 시리얼 끝 4자리를 입력해야 시작하고, 쓰기 직전에 같은 디스크인지 다시 대조합니다.

## 진단

- NVMe 는 상태 로그, SATA 는 SMART 값을 읽습니다. SATA 는 관리자 권한이 필요합니다.
- 못 읽은 값은 추정하지 않고 `N/A` 로 표시합니다. USB 연결 디스크는 상태를 읽지 않습니다.

## 빌드와 시험

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\tests\run.ps1
```

Windows 내장 `csc.exe` 로 빌드하므로 SDK 가 필요 없습니다. 결과는 `dist` 폴더에 나옵니다. 시험은 실제 디스크를 소거하지 않습니다.

## 예전 코드

- `_archive/wpf-suite`: 이전 WPF 앱 모음. 빌드에 쓰지 않습니다.
- 디스크 복제 코드는 `_archive/wpf-suite/Apps/Clone` 에 있으며 별도 유틸로 만들 예정입니다.

## 이용 조건

누구나 무료로 사용할 수 있으며 상업적 재판매는 금지합니다. 보증 없이 제공됩니다.

공식 블로그: https://blog.naver.com/pcpara
