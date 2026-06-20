# DiskGuardian Pro

Windows용 엔터프라이즈급 디스크 관리 유틸리티입니다. C# / WPF (.NET 9.0)으로 제작되었습니다.

---

## 개요

DiskGuardian Pro는 저장 장치의 전체 생명주기를 관리하는 Windows 데스크톱 애플리케이션입니다. 건강 상태 모니터링, 성능 벤치마크, 보안 소거, 파티션 관리, 복구 미디어 제작까지 전문적인 디스크 관리 기능을 하나의 UI에서 제공합니다. 모든 파괴적 작업은 감사 로그에 기록되며, 다중 안전장치로 보호됩니다.

---

## 시스템 요구사항

| 항목 | 요구사항 |
|------|----------|
| 운영체제 | Windows 10 / 11 (64비트) |
| 런타임 | .NET 9.0 (Windows) |
| 권한 | 관리자 권한 필요 (디스크 I/O 및 WMI 접근) |
| 의존성 | Windows Management Instrumentation (WMI) |

---

## 기능

### 대시보드

시스템 전체 디스크 현황을 실시간으로 파악합니다.

- SSD / HDD / NVMe / USB 드라이브를 유형별로 집계
- 전체 용량 및 사용량 요약 (KPI 카드 4종)
- 평균 디스크 건강 점수
- 용량 사용률 및 시스템 건강 차트

---

### 디스크 관리자

WMI(`Win32_DiskDrive`)를 통해 연결된 모든 물리 디스크를 열거합니다.

- 디스크 모델명, 시리얼, 인터페이스(SATA / NVMe / USB) 표시
- 파티션 목록 및 파일시스템 정보 (드라이브 레터, 레이블, 크기, 여유 공간)
- 시스템 디스크 및 부팅 파티션 식별

---

### SMART 모니터

디스크별 S.M.A.R.T. 속성을 실시간으로 조회합니다.

- 속성 ID, 이름, Current / Worst / Threshold / Raw Value 표시
- 임계값 초과 항목 상태 경고

---

### 벤치마크 랩

실제 파일 I/O를 통해 디스크 성능을 측정합니다.

| 테스트 항목 | 방식 |
|-------------|------|
| 순차 쓰기 | 64 MB 순차 쓰기 |
| 순차 읽기 | 64 MB 순차 읽기 |
| 랜덤 4K 쓰기 | 4K 랜덤 쓰기 500회 |
| 랜덤 4K 읽기 | 4K 랜덤 읽기 500회 |

- 측정 결과를 히스토리 테이블에 누적 저장 (날짜 / 모델 / 속도)
- 모든 벤치마크 이벤트는 감사 로그에 기록

---

### 보안 소거

디스크를 완전히 소거하여 데이터를 복원 불가능하게 만듭니다.

**소거 알고리즘**

| 방식 | 설명 |
|------|------|
| 빠른 소거 | 파티션 테이블 제거 |
| 제로 필 | 전체 섹터를 0으로 덮어쓰기 |
| DoD 5220.22-M | 미국 국방부 표준 3-pass 소거 |

- 시스템 디스크 소거 차단 (안전장치)
- 이중 확인 절차 (설정에서 활성화 가능)
- 소거 속도 및 남은 시간(ETA) 실시간 표시
- 소거 완료 후 위생 인증서 자동 발급
- 모든 작업을 감사 로그에 기록

---

### NVMe 센터

NVMe 컨트롤러 정보를 조회하고 관리합니다.

- 컨트롤러 모델, 벤더, PCIe 세대, 네임스페이스 ID, 섹터 크기 표시
- 암호화 소거 — PowerShell `Clear-Disk`를 통한 암호화 기반 소거
- 블록 소거 — 블록 단위 소거 실행
- 소거 진행률 실시간 표시

---

### SSD 툴박스

SSD 수명 관리 및 최적화 도구입니다.

- 수명 점수, TRIM 상태, 호스트 쓰기량 / NAND 쓰기량 표시
- TRIM 최적화 — `defrag.exe /retrim` 실행
- 오버 프로비저닝 설정 — `diskpart` 볼륨 축소를 통해 예비 공간 확보 (0–30% 슬라이더)
- SMART 속성 파싱으로 실측 건강 점수 산출

---

### 파티션 관리자

`diskpart`를 통해 파티션을 시각적으로 관리합니다.

- 파티션 레이아웃 바 시각화 (비율 기반)
- 파티션 포맷 (파일시스템 선택)
- 파티션 삭제
- 디스크 스타일 변환 (GPT ↔ MBR)
- diskpart 스크립트 자동 생성 및 실행

---

### 클론 센터

`robocopy`를 이용한 파일 기반 디스크 복제입니다.

- 소스 / 대상 디스크 선택
- 3가지 복제 모드 지원
- 안전 검사 — 시스템 디스크 보호, 대상 용량 사전 검증
- 복제 속도 및 남은 시간(ETA) 실시간 파싱 및 표시
- 복제 시작 전 이중 확인 절차

---

### WinPE 빌더

Windows PE 기반 복구 미디어를 제작합니다.

- USB 드라이브 또는 ISO 파일로 출력
- WIM 파일 자동 탐지 및 수동 지정
- 드라이버 주입, 자동 시작, 네트워크 지원 옵션
- DISM을 통한 WIM 마운트 및 구성 요소 주입
- 빌드 로그 실시간 출력

---

### 리포트 & 인증서

소거 작업에 대한 증빙 문서를 관리합니다.

- 소거 완료 시 위생 인증서 자동 생성 (JSON 저장)
- 인증서 상세 조회 — 드라이브 모델, 시리얼, 소거 방식, 날짜, 검증 상태
- HTML 형식으로 리포트 내보내기
- 전체 데이터셋 JSON 내보내기

인증서 저장 경로: `%ProgramData%\DiskGuardian\Certificates\`

---

### 로그 & 감사

모든 민감한 작업의 감사 추적을 제공합니다.

- JSONL 형식으로 이벤트 기록 (`%ProgramData%\DiskGuardian\Audit\audit.jsonl`)
- 레벨 / 소스 / 키워드 필터링
- CSV 내보내기
- 로그 초기화 (확인 절차 포함)

---

### 설정

애플리케이션 동작을 조정합니다.

**보안 설정**

| 항목 | 설명 |
|------|------|
| 시스템 디스크 보호 | 시스템 드라이브에 대한 파괴적 작업 차단 |
| 이중 확인 | 소거 / 복제 작업 전 재확인 요구 |
| 인증서 자동 발급 | 소거 완료 시 자동으로 인증서 생성 |

**환경설정**

| 항목 | 설명 |
|------|------|
| 온도 단위 | 섭씨 / 화씨 전환 |
| 언어 | English / 한국어 |
| 새로고침 주기 | 디스크 정보 갱신 간격 |
| 업데이트 채널 | Stable / Beta |

설정 파일 경로: `%ProgramData%\DiskGuardian\Config\settings.json`

---

## 아키텍처

```
DiskGuardian/
├── Models/                   데이터 모델 (DiskInfo, PartitionInfo, SmartAttribute, WipeCertificate 등)
├── ViewModels/               MVVM ViewModel — 비즈니스 로직 및 커맨드
├── Views/                    WPF XAML UI (13개 화면)
├── Services/
│   ├── DiskService.cs        WMI 디스크 열거
│   ├── EraseService.cs       보안 소거 엔진
│   ├── AuditLogService.cs    감사 로그 기록 / 조회
│   ├── CertificateService.cs 위생 인증서 생성 / 내보내기
│   ├── WinpeService.cs       WinPE 미디어 빌드
│   ├── LocalizationService.cs 다국어 처리
│   └── SettingsService.cs    설정 로드 / 저장
├── MVVM/                     ICommand 베이스 클래스
├── Theme/
│   ├── ColorPalette.xaml     다크 엔터프라이즈 컬러 팔레트
│   └── Styles.xaml           공통 컨트롤 스타일
├── App.xaml / App.xaml.cs
└── MainWindow.xaml / MainWindow.xaml.cs
```

**패턴**: MVVM, 커맨드 기반 내비게이션, DataTemplate 뷰 라우팅

**시스템 통합**: WMI · PowerShell · diskpart · defrag.exe · robocopy · DISM

---

## 데이터 저장 경로

| 데이터 종류 | 경로 |
|-------------|------|
| 설정 파일 | `%ProgramData%\DiskGuardian\Config\settings.json` |
| 감사 로그 | `%ProgramData%\DiskGuardian\Audit\audit.jsonl` |
| 위생 인증서 | `%ProgramData%\DiskGuardian\Certificates\` |
| 시작 오류 로그 | 실행 파일 위치의 `startup_error.txt` |

---

## 안전장치

파괴적 작업에는 다중 안전장치가 적용됩니다.

- **시스템 디스크 보호** — 운영체제가 설치된 드라이브에 대한 소거 / 포맷 / 복제 대상 지정 차단
- **이중 확인** — 소거 / 복제 실행 전 별도 확인 다이얼로그
- **용량 검증** — 복제 시 대상 디스크 용량을 소스와 비교하여 사전 차단
- **전역 예외 처리** — AppDomain 및 WPF Dispatcher 수준의 미처리 예외 포착 및 안전 종료

---

## 다국어 지원

영어(English) 및 한국어를 지원합니다. 설정 화면에서 언어를 변경하면 재시작 없이 UI가 즉시 전환됩니다.

---

## 빌드

```powershell
dotnet build DiskGuardian.csproj -c Release
dotnet publish DiskGuardian.csproj -c Release -r win-x64 --self-contained false
```

> 디스크 I/O 및 WMI 접근에 관리자 권한이 필요합니다. 반드시 관리자 권한으로 실행하세요.

---

## 기술 스택

| 항목 | 내용 |
|------|------|
| 언어 | C# (.NET 9.0) |
| UI 프레임워크 | WPF (Windows Presentation Foundation) |
| 디스크 정보 | WMI — `Win32_DiskDrive`, `Win32_DiskPartition`, `Win32_LogicalDisk` |
| 설정 형식 | JSON |
| 감사 로그 형식 | JSONL (JSON Lines) |
| 시스템 도구 | PowerShell · diskpart · defrag.exe · robocopy · DISM |
| 아키텍처 패턴 | MVVM |
| 테마 | 다크 엔터프라이즈 (배경 `#0E1117` · 액센트 시안 `#00D9FF`) |
