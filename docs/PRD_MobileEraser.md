# DiskGuardian Mobile Eraser — 제품 요구사항 정의서 (PRD)

> 버전: 1.0  
> 작성일: 2026-06-20  
> 목표: 중고폰 매장/리퍼비시 업체를 위한 전문 스마트폰 초기화·검수·인증 플랫폼

---

## 제품 개요

### 한 줄 정의
Android / iPhone 중고 기기를 연결해 하드웨어 검수, 보안 상태 확인, 데이터 초기화, 인증서 발급까지 한 화면에서 처리하는 Windows 데스크톱 앱.

### 대상 사용자
| 세그먼트 | 핵심 니즈 |
|---|---|
| 중고폰 매장 | 빠른 검수 + 초기화 + 판매용 인증서 |
| 리퍼비시 업체 | 다수 기기 동시 처리, 재고 관리 |
| 기업 자산 폐기 | 데이터 삭제 증명, 감사 리포트 |
| 개인 사용자 | 중고 판매 전 개인정보 완전 삭제 |

### 포지셔닝
- DiskGuardian Pro와 **완전 독립 제품** (대상 기기가 스마트폰)
- 공유: 감사 로그 구조(JSONL), 인증서 모델, 다크 테마, 한/영 로컬라이제이션
- 기술 스택: **WinUI 3** + .NET 9 + Android ADB + Apple Configurator 연동

---

## 기술 스택

| 항목 | 선택 | 비고 |
|---|---|---|
| UI | WinUI 3 | Fluent UI, 다중 기기 카드 레이아웃에 적합 |
| 런타임 | .NET 9 (Windows) | |
| Android 연동 | ADB (Android Debug Bridge) | USB + Wi-Fi ADB 지원 |
| Android 자동화 | ADB shell 명령 | 초기화, 정보 조회, 검수 |
| iPhone 연동 | iTunes COM API / libimobiledevice | Windows에서 접근 가능한 유일한 경로 |
| iPhone 초기화 | Apple Configurator 가이드 모드 | Windows에서 직접 초기화 API 없음 |
| USB 감지 | Windows USB Device API (`SetupDi`) | 기기 연결/해제 이벤트 |
| 재고 DB | SQLite (Microsoft.Data.Sqlite) | 로컬 재고/작업 이력 관리 |
| 리포트 | HTML → PDF (PuppeteerSharp headless) | |
| 로그/인증서 | JSONL + SHA-256 (Pro와 동일 구조) | |

---

## 플랫폼별 제약 사항 (설계 전제)

### Android
- ADB 활성화 필요 (개발자 옵션 → USB 디버깅)
- 제조사별 드라이버 설치 필요 (Samsung, LG, Xiaomi 등)
- 일부 기능은 루팅 없이 불가 (딥 검수 항목)
- **초기화는 ADB `wipe` 명령으로 가능** (일부 제조사 제한 있음)

### iPhone
- Windows에서 Apple의 공식 초기화 API 없음
- iTunes COM API로 기기 정보 조회 가능
- **초기화는 사용자 가이드 모드** (앱이 단계별 안내, 수동 조작)
- Activation Lock / Find My 상태 확인은 IMEI 기반 API 조회
- Apple Configurator는 macOS 전용 → Windows에서는 연동 불가, 대신 MDM 프로파일 배포로 일부 대체

---

## 개발 단계

---

## Phase 1 — 기반 구축 + Device Discovery
**기간 목표: 3주**  
**목표: USB 연결 감지 + 기기 정보 조회 파이프라인 완성**

### 1-1. 프로젝트 셋업

**솔루션 구조**
```
DiskGuardian.MobileEraser/
├── Models/
│   ├── DeviceInfo.cs          기기 정보 모델
│   ├── InspectionResult.cs    검수 결과
│   ├── EraseRecord.cs         초기화 기록
│   └── InventoryItem.cs       재고 항목
├── ViewModels/
├── Views/
├── Services/
│   ├── UsbMonitorService.cs   USB 연결 감지
│   ├── AdbService.cs          Android ADB 래퍼
│   ├── ItunesService.cs       iPhone iTunes COM
│   ├── DeviceDetector.cs      Android/iPhone 자동 판별
│   ├── AuditLogService.cs     JSONL 감사 로그
│   ├── CertificateService.cs  초기화 인증서
│   └── InventoryService.cs    SQLite 재고 관리
├── Core/
│   └── AdbRunner.cs           ADB 프로세스 실행기
└── App.xaml.cs
```

**NuGet 패키지**
- `Microsoft.Data.Sqlite`
- `PuppeteerSharp` (PDF 리포트)

**ADB 번들**
- `platform-tools/adb.exe` 를 앱 리소스에 포함 (Google 라이선스 확인)

**완료 조건**
- 프로젝트 빌드 성공
- WinUI 3 기본 창 실행 확인

---

### 1-2. USB 모니터 서비스 (`UsbMonitorService.cs`)

**목적**: 기기 연결/해제 이벤트 실시간 감지

```csharp
public class UsbMonitorService
{
    event EventHandler<DeviceConnectedEventArgs> DeviceConnected;
    event EventHandler<DeviceDisconnectedEventArgs> DeviceDisconnected;

    void StartMonitoring();
    void StopMonitoring();
}
```

**구현 방식**
- `WM_DEVICECHANGE` Windows 메시지 후킹
- 연결된 기기의 VID/PID 기반 제조사 판별
- Android/Apple 기기 자동 분류

**완료 조건**
- Android 연결 시 이벤트 발생 확인
- iPhone 연결 시 이벤트 발생 확인
- 해제 시 이벤트 발생 확인

---

### 1-3. ADB 서비스 (`AdbService.cs`)

**목적**: Android 기기 정보 조회 및 명령 실행

```csharp
public class AdbService
{
    // 연결된 기기 목록
    Task<List<AdbDevice>> GetDevicesAsync();

    // 기기 정보 조회
    Task<AndroidDeviceInfo> GetDeviceInfoAsync(string serial);

    // ADB shell 명령 실행
    Task<string> RunShellCommandAsync(string serial, string command, CancellationToken ct);

    // ADB 연결 상태 확인
    Task<bool> IsDeviceAuthorizedAsync(string serial);
}
```

**조회 항목 (getprop 명령)**
```
ro.product.model          → 모델명
ro.product.manufacturer   → 제조사
ro.serialno               → 시리얼번호
ro.build.version.release  → Android 버전
ro.build.version.sdk      → SDK 버전
gsm.imei                  → IMEI
ro.product.locale         → 언어/지역
```

**완료 조건**
- Samsung Galaxy 기기 연결 후 모델명/시리얼/IMEI 조회 성공
- ADB 미승인 기기에서 경고 표시 확인

---

### 1-4. iTunes 서비스 (`ItunesService.cs`)

**목적**: iTunes COM API로 iPhone 기기 정보 조회

```csharp
public class ItunesService
{
    Task<bool> IsItunesInstalledAsync();
    Task<List<IosDeviceInfo>> GetConnectedDevicesAsync();
    Task<IosDeviceInfo> GetDeviceInfoAsync(string udid);
}
```

**조회 항목 (iTunes COM)**
```
Name          → 기기 이름
ProductType   → iPhone14,3 등
SerialNumber  → 시리얼번호
IMEI          → IMEI
Capacity      → 저장용량
BatteryLevel  → 배터리 잔량
ProductVersion → iOS 버전
```

**iTunes 미설치 처리**
- iTunes 미설치 감지 → 설치 안내 다이얼로그
- Microsoft Store 버전 iTunes는 COM 미지원 → 클래식 버전 안내

**완료 조건**
- iPhone 연결 후 모델/시리얼/iOS 버전 조회 성공
- iTunes 미설치 시 안내 메시지 확인

---

### 1-5. Device Discovery UI

**메인 화면 레이아웃**
```
┌─────────────────────────────────────────────┐
│  연결된 기기 (3)          [새로고침] [설정]  │
├──────────┬──────────┬──────────┬────────────┤
│ 기기 카드 │ 기기 카드 │ 기기 카드 │  + 연결  │
│ Galaxy S21│ iPhone 13│ Redmi 9  │   대기    │
│ Android   │ iOS 15.4 │ Android  │           │
│ ● 연결됨  │ ● 연결됨 │ ⚠ 미승인 │           │
└──────────┴──────────┴──────────┴────────────┘
```

**기기 카드 표시 항목**
- 제조사 로고 아이콘
- 모델명
- OS / 버전
- 배터리 잔량
- 연결 상태 (연결됨 / 미승인 / 초기화 필요)
- 선택 시 상세 패널로 전환

**완료 조건**
- Android + iPhone 동시 연결 시 각각 카드 표시 확인

---

## Phase 2 — Device Inspection (하드웨어 검수)
**기간 목표: 4주**  
**목표: 하드웨어 기능 자동/반자동 검수 완성**

### 2-1. 검수 항목 정의

| 항목 | Android | iPhone | 방식 |
|---|---|---|---|
| 카메라 | ✅ | ✅ | 앱 실행 → 미리보기 |
| 마이크 | ✅ | ✅ | 녹음 테스트 |
| 스피커 | ✅ | ✅ | 음원 재생 |
| 터치스크린 | ✅ | ✅ | 드로잉 테스트 |
| Wi-Fi | ✅ | ✅ | 스캔 목록 조회 |
| Bluetooth | ✅ | ✅ | 스캔 가능 여부 |
| 배터리 상태 | ✅ | ✅ | 용량 / 사이클 수 |
| 저장공간 | ✅ | ✅ | 전체 / 사용량 |
| IMEI 유효성 | ✅ | ✅ | Luhn 알고리즘 검증 |
| 화면 불량 | ✅ | ✅ | 단색 풀스크린 수동 확인 |

**검수 결과 등급**
```
A급 — 모든 항목 정상
B급 — 경미한 결함 1~2개
C급 — 주요 결함 1개 이상
불합격 — 초기화 불가 / 잠금 해제 불가
```

---

### 2-2. Android 검수 엔진

**자동 검수 (ADB)**
```csharp
public class AndroidInspectionService
{
    Task<BatteryInfo> GetBatteryInfoAsync(string serial);
    // dumpsys battery → level, health, temperature, voltage, cycle_count

    Task<StorageInfo> GetStorageInfoAsync(string serial);
    // df /data → 전체/사용/여유

    Task<WifiInfo> GetWifiInfoAsync(string serial);
    // dumpsys wifi → 스캔 목록 수

    Task<bool> CheckBluetoothAsync(string serial);
    // dumpsys bluetooth_manager → enabled 상태
}
```

**반자동 검수 (기기 화면 안내)**
- 앱에서 ADB를 통해 테스트 앱 실행 또는 설정 화면 열기
- PC 화면에서 검수자가 기기 화면 보며 결과 입력 (Pass / Fail)

**완료 조건**
- Galaxy S21 배터리 잔량, 사이클 수 조회 성공
- 검수 결과 저장 및 등급 산출 확인

---

### 2-3. iPhone 검수 엔진

**iTunes COM 조회 항목**
```csharp
public class IosInspectionService
{
    Task<IosBatteryInfo> GetBatteryInfoAsync(string udid);
    // BatteryCurrentCapacity, BatteryIsCharging

    Task<IosStorageInfo> GetStorageInfoAsync(string udid);
    // TotalDiskCapacity, TotalDataAvailable

    Task<string> GetActivationStateAsync(string udid);
    // Activated / Unactivated / MFI (Find My 잠금)
}
```

**반자동 검수 (단계별 가이드)**
- PC 화면에서 검수 항목 안내 → 검수자 기기 조작 → 결과 입력

**완료 조건**
- iPhone 13 배터리 용량, 저장공간 조회 성공

---

### 2-4. 검수 결과 UI

```
┌─────────────────────────────────────────┐
│ Galaxy S21  |  검수 결과: A급           │
├─────────────────────────────────────────┤
│ ✅ 배터리    89% / 사이클 142회         │
│ ✅ 저장공간  128GB / 사용 34GB          │
│ ✅ Wi-Fi     스캔 가능 (12개 AP 검출)   │
│ ✅ Bluetooth 활성화 확인                │
│ ✅ 카메라    Pass (수동)                │
│ ✅ 터치      Pass (수동)                │
│ ⚠️ 스피커   Fail (수동) — 잡음 있음    │
├─────────────────────────────────────────┤
│ 등급: B급   [검수 완료] [재검수]        │
└─────────────────────────────────────────┘
```

---

## Phase 3 — Security Check (보안 상태 확인)
**기간 목표: 2주**  
**목표: 초기화 전 보안 잠금 상태 자동 확인**

### 3-1. Android 보안 확인

```csharp
public class AndroidSecurityChecker
{
    // Google 계정 로그인 여부 (FRP 활성화 판단)
    Task<FrpStatus> CheckFrpStatusAsync(string serial);
    // ADB shell content query --uri content://settings/secure --where "name='android_id'"

    // OEM Unlock 상태
    Task<bool> IsOemUnlockEnabledAsync(string serial);
    // ADB shell getprop ro.oem_unlock_supported

    // 화면 잠금 여부
    Task<bool> HasScreenLockAsync(string serial);
    // ADB shell dumpsys deviceidle | grep "mScreenLocked"
}
```

**FRP (Factory Reset Protection) 상태**
| 상태 | 의미 | 초기화 가능? |
|---|---|---|
| FRP 없음 | Google 계정 미등록 | ✅ 바로 가능 |
| FRP 있음 | Google 계정 등록됨 | ⚠️ 초기화 후 Google 인증 필요 |
| FRP 잠금 | 무단 초기화 감지됨 | ❌ Google 계정 해제 필요 |

---

### 3-2. iPhone 보안 확인

```csharp
public class IosSecurityChecker
{
    // Activation Lock 상태 (iTunes COM)
    Task<ActivationLockStatus> CheckActivationLockAsync(string udid);

    // Find My iPhone 상태 (IMEI 기반 외부 API 조회)
    Task<FindMyStatus> CheckFindMyAsync(string imei);

    // iCloud 로그아웃 여부 (iTunes COM)
    Task<bool> IsSignedOutOfIcloudAsync(string udid);
}
```

**Activation Lock 상태**
| 상태 | 의미 | 초기화 가능? |
|---|---|---|
| 잠금 없음 | Apple ID 미등록 or 로그아웃 | ✅ 바로 가능 |
| 잠금 있음 | Find My 활성화 | ⚠️ 소유자 Apple ID 해제 필요 |
| 분실 모드 | 소유자가 분실 신고 | ❌ 초기화 불가 |

**완료 조건**
- FRP 상태 자동 감지 및 경고 표시 확인
- Activation Lock 상태 표시 확인

---

## Phase 4 — Erase Center (데이터 초기화)
**기간 목표: 4주**  
**목표: Android 자동 초기화 + iPhone 가이드 초기화 완성**

### 4-1. Android 초기화 엔진

**초기화 방식 선택**
| 방식 | 설명 | 조건 |
|---|---|---|
| ADB 공장 초기화 | `adb shell wipe data` | ADB 승인 필요 |
| ADB 리커버리 초기화 | Recovery 모드 진입 후 wipe | ADB 승인 필요 |
| 수동 가이드 | 설정 → 초기화 단계 안내 | ADB 불가 기기 |

```csharp
public class AndroidEraseService
{
    Task<EraseResult> EraseAsync(
        string serial,
        AndroidEraseMethod method,
        IProgress<EraseProgress> progress,
        CancellationToken ct);

    // 초기화 후 재부팅 및 FRP 상태 재확인
    Task<bool> VerifyEraseAsync(string serial);
}
```

**초기화 후 검증**
- 재부팅 대기 (최대 3분)
- 재연결 후 기기 상태 확인
- 초기 설정 화면 진입 확인 (adb shell dumpsys activity)
- FRP 활성화 여부 재확인

**완료 조건**
- Galaxy S21 ADB 초기화 성공
- 초기화 후 초기 설정 화면 진입 확인
- FRP 상태 재확인 성공

---

### 4-2. iPhone 초기화 가이드 모드

**단계별 안내 (PC 화면)**
```
Step 1/5  설정 앱 열기
          [이미지: 설정 앱 아이콘]
          기기에서 '설정' 앱을 탭하세요.

Step 2/5  Apple ID 로그아웃
          설정 > [이름] > 로그아웃
          ⚠ Find My iPhone이 꺼져야 초기화 가능합니다.

Step 3/5  일반 > iPhone 전송 또는 초기화
          [이미지: 메뉴 경로]

Step 4/5  모든 콘텐츠 및 설정 지우기 탭
          확인 코드 입력 후 '계속' 탭

Step 5/5  초기화 완료 대기
          초기화 완료 후 '완료' 버튼을 눌러주세요.
```

**완료 처리**
- 검수자가 '완료' 버튼 클릭
- iTunes COM으로 기기 상태 재확인 (Activation Lock 해제 여부)
- 초기화 기록 저장

**완료 조건**
- iPhone 가이드 5단계 화면 표시 확인
- 완료 후 기기 상태 재조회 확인

---

### 4-3. 초기화 자동 체크리스트

초기화 전 자동으로 확인 후 진행/차단:

```
[ ] 기기 ADB 연결 상태 확인
[ ] 배터리 20% 이상 확인 (미만이면 경고)
[ ] Activation Lock / FRP 상태 확인
[ ] 검수 완료 여부 확인
[ ] 검수자 확인 (이름/사번 입력)
```

---

## Phase 5 — Multi Device Mode (다중 기기 동시 처리)
**기간 목표: 3주**  
**목표: 허브/USB 허브로 여러 기기 동시 초기화**

### 5-1. 다중 기기 대시보드

```
┌──────────┬──────────┬──────────┬──────────┐
│ 기기 1   │ 기기 2   │ 기기 3   │ 기기 4   │
│ S21      │ iPhone13 │ Redmi 9  │ Pixel 6  │
│ 초기화중  │ 검수중   │ 대기중   │ 완료     │
│ ████░░ 67%│          │          │ ✅       │
└──────────┴──────────┴──────────┴──────────┘
```

### 5-2. 병렬 작업 엔진

```csharp
public class MultiDeviceOrchestrator
{
    // 모든 연결 기기에 동일 작업 일괄 실행
    Task RunBatchAsync(
        List<string> deviceSerials,
        DeviceTask task,
        IProgress<BatchProgress> progress,
        CancellationToken ct);
}
```

- 기기별 독립 CancellationToken
- 개별 기기 실패가 다른 기기에 영향 없음
- 전체 진행률 + 기기별 진행률 동시 표시

**완료 조건**
- 4개 Android 동시 초기화 성공
- 1개 실패 시 나머지 3개 계속 진행 확인

---

## Phase 6 — Device Certification (초기화 인증서)
**기간 목표: 2주**  
**목표: 법적 효력 있는 초기화 증명서 발급**

### 6-1. 초기화 인증서 모델

```csharp
public class MobileEraseCertificate
{
    public string CertificateId { get; set; }    // UUID
    public string DeviceModel { get; set; }
    public string SerialNumber { get; set; }
    public string Imei { get; set; }
    public string OsVersion { get; set; }
    public string EraseMethod { get; set; }
    public DateTime ErasedAtUtc { get; set; }
    public string InspectionGrade { get; set; }  // A / B / C
    public string OperatorName { get; set; }
    public string Signature { get; set; }         // SHA-256
    public string VerificationStatus { get; set; }
}
```

---

### 6-2. 중고 판매용 상태 보고서

**PDF 출력 항목**
```
┌─────────────────────────────────────┐
│     DiskGuardian Mobile Eraser      │
│         기기 상태 보고서             │
├─────────────────────────────────────┤
│ 모델: Samsung Galaxy S21            │
│ IMEI: 358 xxxx xxxx xxxx            │
│ 시리얼: R5CN xxxxxxxx               │
│ 검수 등급: A급                       │
│ 초기화 방식: ADB 공장 초기화         │
│ 초기화 완료: 2026-06-20 14:32 UTC   │
│ 검수자: 홍길동                       │
├─────────────────────────────────────┤
│ 검수 항목                           │
│ ✅ 배터리 89% / 142 사이클          │
│ ✅ 저장공간 정상                    │
│ ✅ 카메라 정상                      │
│ ✅ 터치 정상                        │
│ ✅ Wi-Fi / BT 정상                  │
├─────────────────────────────────────┤
│ 인증서 ID: DGM-2026-XXXXXX          │
│ 서명 검증: ✅ 유효                  │
│         [QR 코드]                   │
└─────────────────────────────────────┘
```

**완료 조건**
- PDF 생성 성공
- QR 코드로 인증서 온라인 검증 (선택 기능)

---

## Phase 7 — Inventory Manager (재고 관리)
**기간 목표: 2주**  
**목표: 입고/출고/상태 관리 SQLite DB**

### 7-1. 재고 데이터 모델

```csharp
public class InventoryItem
{
    public int Id { get; set; }
    public string DeviceModel { get; set; }
    public string SerialNumber { get; set; }
    public string Imei { get; set; }
    public string InspectionGrade { get; set; }
    public string Status { get; set; }   // 입고 / 검수완료 / 초기화완료 / 판매완료
    public DateTime ReceivedAt { get; set; }
    public DateTime? SoldAt { get; set; }
    public string Notes { get; set; }
}
```

### 7-2. 재고 UI

- 재고 목록 테이블 (검색/필터: 모델, 등급, 상태)
- 입고 등록 (검수 완료 시 자동 등록 옵션)
- 출고 처리
- 상태 이력 추적

**완료 조건**
- 초기화 완료 후 재고 자동 등록 확인
- 모델/IMEI 검색 동작 확인

---

## Phase 8 — Reports (리포트)
**기간 목표: 1주**  
**목표: 일일/기간별 작업 통계**

### 8-1. 리포트 항목

**일일 작업 리포트**
- 처리 기기 수
- 초기화 성공/실패 수
- 검수 등급 분포 (A/B/C)
- 평균 처리 시간

**초기화 성공률**
- 기간 선택 (일/주/월)
- Android / iPhone 별도 통계
- 실패 원인 분류 (FRP 잠금 / 배터리 부족 / ADB 오류 등)

**검수 통계**
- 항목별 불량 빈도
- 제조사별 불량률

**출력**: PDF / CSV / Excel

---

## 데이터 저장 경로

| 데이터 | 경로 |
|---|---|
| 재고 DB | `%ProgramData%\DiskGuardian\MobileEraser\inventory.db` |
| 초기화 인증서 | `%ProgramData%\DiskGuardian\MobileEraser\Certificates\` |
| 감사 로그 | `%ProgramData%\DiskGuardian\MobileEraser\Audit\audit.jsonl` |
| 설정 | `%ProgramData%\DiskGuardian\MobileEraser\Config\settings.json` |
| 리포트 출력 | 사용자 지정 |

---

## 안전장치

- Activation Lock / FRP 감지 → 초기화 전 경고 및 확인
- 배터리 20% 미만 → 초기화 차단 (완료 전 방전 방지)
- 초기화 전 검수 완료 여부 확인
- 초기화 인증서 SHA-256 서명 검증
- 다중 기기 작업 중 개별 실패 격리

---

## Phase별 출시 계획

| Phase | 기간 | 주요 기능 | 출시 형태 |
|---|---|---|---|
| 1 | 3주 | 프로젝트 셋업, USB 감지, Android/iPhone 기기 정보 조회 | 내부 |
| 2 | 4주 | Device Inspection — 하드웨어 검수 (Android 자동 + iPhone 가이드) | Alpha |
| 3 | 2주 | Security Check — FRP / Activation Lock 상태 확인 | Alpha |
| 4 | 4주 | Erase Center — Android 자동 초기화 + iPhone 가이드 초기화 | Beta |
| 5 | 3주 | Multi Device Mode — 다중 기기 동시 처리 | Beta |
| 6 | 2주 | Device Certification — 초기화 인증서 + 상태 보고서 PDF | RC |
| 7 | 2주 | Inventory Manager — SQLite 재고 관리 | RC |
| 8 | 1주 | Reports — 일일/기간별 리포트 | v1.0 |
| **합계** | **21주** | | |
