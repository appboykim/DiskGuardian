# DiskGuardian

**한국어** | [English](#english)

Portable disk health check, speed test and erase tool for Windows and Windows PE. **[Read in English ↓](#english)**

디스크 **상태 진단, 속도 측정, 소거**를 한 화면에서 하는 무설치 Windows 프로그램입니다. 컴퓨터 매장의 입고 검사와 폐기 전 소거용으로 만들었습니다.

![진단 화면](docs/images/main.png)

*상태 값은 화면 설명을 위한 예시입니다.*

> **베타 버전입니다.** 소거는 가상의 디스크로만 시험했고 **실제 디스크와 Windows PE에서는 아직 시험하지 않았습니다.** 소거는 되돌릴 수 없으니, 지워도 되는 디스크로 먼저 확인한 뒤 사용하세요.

## 내려받기

[Releases](https://github.com/appboykim/DiskGuardian/releases/latest)에서 받아 실행합니다. 설치 과정은 없습니다.

| 파일 | 쓰는 곳 | 소거할 수 있는 디스크 |
|---|---|---|
| `DiskGuardian.exe` | Windows 10, 11 | Windows가 쓰는 디스크를 뺀 나머지 |
| `DiskGuardian-PE.exe` | Windows PE로 부팅한 상태 | Windows가 깔린 디스크 포함 |

디지털 서명이 없어 SmartScreen 경고가 나올 수 있습니다. 릴리즈에 적힌 SHA-256 값으로 파일을 확인할 수 있습니다.

## 기능

- SATA의 SMART 값과 NVMe 상태 로그로 정상, 주의, 위험 판정
- 순차, 4K 읽기와 쓰기 속도 측정
- NVMe Sanitize, ATA Secure Erase(PE에서만), 전체 덮어쓰기
- 시리얼 끝 4자리 입력, 쓰기 직전 디스크 재확인, 소거 뒤 표본 확인
- 매장명, 고객, 접수번호가 들어가는 보고서(HTML, TXT)
- 못 읽은 값은 추정하지 않고 `N/A`로 표시

사용 방법과 소거 방식별 한계는 **[사용 설명서](docs/사용설명서.md)**에 있습니다.

## 개인정보

프로그램은 인터넷으로 아무것도 보내지 않습니다. 보고서는 `내 문서\DiskGuardian`(PE에서는 프로그램 옆 폴더)에만 저장됩니다. 디스크 시리얼과 직접 입력한 고객 정보가 들어가므로 공유할 때 확인하세요.

## 빌드와 시험

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\tests\run.ps1
```

Windows 내장 `csc.exe`로 빌드하므로 SDK가 필요 없습니다. 결과는 `dist` 폴더에 나옵니다. 시험은 실제 디스크를 소거하지 않습니다.

`_archive`와 `docs/PRD_*.md`는 초기 시제품과 기획 자료로, 배포하는 EXE에는 쓰이지 않습니다. 시제품의 기능 설명은 실제 동작과 다를 수 있습니다.

## 이용 조건

누구나 무료로 사용할 수 있으며 상업적 재판매는 금지합니다. 소스는 공개되어 있지만 오픈소스 라이선스를 적용한 것은 아닙니다. 보증 없이 제공되며, 데이터 손실에 대한 책임은 사용자에게 있습니다.

공식 블로그: https://blog.naver.com/pcpara

---

## English

[한국어](#diskguardian) | **English**

A portable Windows program for **disk health checks, speed tests and erasing**, made for computer shops.

> **Beta.** Erasing has been tested only on simulated disks, **not yet on real disks or in Windows PE.** Erasing cannot be undone, so try it first on a disk you can afford to lose.

> The interface and reports are in Korean only. The [user guide](docs/user-guide.en.md) translates the labels.

### Download

Get the files from [Releases](https://github.com/appboykim/DiskGuardian/releases/latest). There is nothing to install.

| File | Runs on | Can erase |
|---|---|---|
| `DiskGuardian.exe` | Windows 10, 11 | Any disk Windows is not using |
| `DiskGuardian-PE.exe` | Windows PE | Also disks with Windows installed |

The files are not code-signed, so SmartScreen may warn you. Check them against the SHA-256 values in the release notes.

### Features

- Good, caution or bad verdict from SATA SMART values and the NVMe health log
- Sequential and 4K read and write speed
- NVMe Sanitize, ATA Secure Erase (WinPE only) and full overwrite
- Serial number confirmation, a target re-check right before writing, and a sampled check afterwards
- HTML and TXT reports. Values that cannot be read are shown as `N/A`

The program sends nothing over the internet. Reports contain disk serial numbers and any customer details you type in.

### Terms

Free to use; commercial resale is not allowed. The source is public but not under an open-source license. Provided without warranty; you are responsible for any data loss.

Official blog (Korean): https://blog.naver.com/pcpara
