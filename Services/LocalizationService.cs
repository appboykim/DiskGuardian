using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using DiskGuardian.Models;

namespace DiskGuardian.Services
{
    public class LocalizationService : INotifyPropertyChanged
    {
        private const string English = "English (US)";
        private const string Korean = "한국어 (Korean)";

        private readonly Dictionary<string, Dictionary<string, string>> _resources = new()
        {
            [English] = new Dictionary<string, string>
            {
                ["App.BrandTag"] = "ENTERPRISE PLATFORM",
                ["App.Title"] = "DiskGuardian Pro",
                ["App.HeaderTitle"] = "DiskGuardian Professional Storage Suite",
                ["App.HeaderSubtitle"] = "Enterprise SSD/HDD sanitization & diagnostic management tool",
                ["App.StatusOnline"] = "System Online",
                ["App.PrivilegeAdmin"] = "Privilege: Administrator",

                ["Nav.MonitorGroup"] = "MONITOR & DIAGNOSE",
                ["Nav.Dashboard"] = "Dashboard",
                ["Nav.DiskManager"] = "Disk Manager",
                ["Nav.SmartMonitor"] = "SMART Monitor",
                ["Nav.BenchmarkLab"] = "Benchmark Lab",
                ["Nav.ToolsGroup"] = "TOOLS & OPERATIONS",
                ["Nav.SecureErase"] = "Secure Erase Center",
                ["Nav.NvmeCenter"] = "NVMe Center",
                ["Nav.SsdToolbox"] = "SSD Toolbox",
                ["Nav.PartitionManager"] = "Partition Manager",
                ["Nav.CloneCenter"] = "Clone Center",
                ["Nav.WinpeBuilder"] = "WinPE Builder",
                ["Nav.SystemGroup"] = "SYSTEM & REPORTS",
                ["Nav.Reports"] = "Reports & Certs",
                ["Nav.Logs"] = "Logs & Audit",
                ["Nav.Settings"] = "Settings",

                ["Settings.Title"] = "Global Settings",
                ["Settings.Subtitle"] = "Adjust global configuration profiles, security preferences, and check software updates.",
                ["Settings.SecuritySection"] = "SECURITY & SAFETY POLICIES",
                ["Settings.ProtectSystemDisk"] = "Enforce System Boot Drive Write Protection Shield",
                ["Settings.ProtectSystemDiskHelp"] = "Prevents format, partition deletion, and cryptographic sanitize operations on the OS boot volume (typically C:).",
                ["Settings.DoubleConfirm"] = "Require Double-Confirmation Validation before Sanitization",
                ["Settings.DoubleConfirmHelp"] = "Forces a manual warning checkbox validation and confirmation sequence before initializing any disk erase logic.",
                ["Settings.AutoCertificates"] = "Auto-Generate and Local Backup Wipe Certificates",
                ["Settings.AutoCertificatesHelp"] = "Automatically writes a signed sanitization proof (HTML certificate and JSON metadata) to local store on success.",
                ["Settings.PreferencesSection"] = "GLOBAL PREFERENCES & INTERFACE",
                ["Settings.TemperatureUnit"] = "Telemetry Temperature Unit:",
                ["Settings.Celsius"] = "Celsius (°C)",
                ["Settings.Fahrenheit"] = "Fahrenheit (°F)",
                ["Settings.Language"] = "Application Language:",
                ["Settings.LanguageHelp"] = "Set system visual display language",
                ["Settings.RefreshInterval"] = "WMI Storage Refresh Interval:",
                ["Settings.RefreshIntervalHelp"] = "Data poll frequency for drive metrics",
                ["Settings.UpdateChannel"] = "Software Update Channel:",
                ["Settings.UpdateChannelHelp"] = "Toggle stability target levels",
                ["Settings.Save"] = "SAVE GLOBAL PROFILES",
                ["Settings.SystemInfo"] = "SYSTEM INFORMATION",
                ["Settings.SoftwareVersion"] = "SOFTWARE VERSION",
                ["Settings.LicenseSubscription"] = "LICENSE SUBSCRIPTION",
                ["Settings.LicenseExpiration"] = "LICENSE EXPIRATION",
                ["Settings.LicensedOrganization"] = "LICENSED ORGANIZATION",
                ["Settings.CheckUpdates"] = "CHECK FOR SOFTWARE UPDATES",
                ["Settings.LocalInstallation"] = "Local installation",
                ["Settings.NotEnforced"] = "Not enforced",
                ["Settings.SavedTitle"] = "Settings Saved",
                ["Settings.SavedMessage"] = "Global settings saved to:",
                ["Settings.UpdateTitle"] = "Software Update",
                ["Settings.NoManifest"] = "No update manifest is configured.",
                ["Settings.PlaceManifest"] = "Place a deployment manifest at:",
                ["Settings.ManifestChannelMismatch"] = "Configured update manifest channel does not match the selected channel.",
                ["Settings.UpdateAvailable"] = "Update available:",
                ["Settings.ReleaseDate"] = "Release date:",
                ["Settings.Download"] = "Download:",
                ["Settings.NoNewerRelease"] = "No newer release found in configured manifest.",
                ["Settings.Current"] = "Current:",
                ["Settings.Manifest"] = "Manifest:",
                ["Settings.UpdateFailed"] = "Update check failed:"
            },
            [Korean] = new Dictionary<string, string>
            {
                ["App.BrandTag"] = "엔터프라이즈 플랫폼",
                ["App.Title"] = "DiskGuardian Pro",
                ["App.HeaderTitle"] = "DiskGuardian 전문가용 스토리지 관리 도구",
                ["App.HeaderSubtitle"] = "기업용 SSD/HDD 삭제, 진단, 관리 유틸리티",
                ["App.StatusOnline"] = "시스템 온라인",
                ["App.PrivilegeAdmin"] = "권한: 관리자",

                ["Nav.MonitorGroup"] = "모니터링 및 진단",
                ["Nav.Dashboard"] = "대시보드",
                ["Nav.DiskManager"] = "디스크 관리자",
                ["Nav.SmartMonitor"] = "SMART 모니터",
                ["Nav.BenchmarkLab"] = "벤치마크",
                ["Nav.ToolsGroup"] = "도구 및 작업",
                ["Nav.SecureErase"] = "보안 삭제 센터",
                ["Nav.NvmeCenter"] = "NVMe 센터",
                ["Nav.SsdToolbox"] = "SSD 도구",
                ["Nav.PartitionManager"] = "파티션 관리자",
                ["Nav.CloneCenter"] = "복제 센터",
                ["Nav.WinpeBuilder"] = "WinPE 제작",
                ["Nav.SystemGroup"] = "시스템 및 보고서",
                ["Nav.Reports"] = "보고서 및 인증서",
                ["Nav.Logs"] = "로그 및 감사",
                ["Nav.Settings"] = "설정",

                ["Settings.Title"] = "전역 설정",
                ["Settings.Subtitle"] = "전역 구성, 보안 정책, 업데이트 확인 설정을 조정합니다.",
                ["Settings.SecuritySection"] = "보안 및 안전 정책",
                ["Settings.ProtectSystemDisk"] = "시스템 부팅 드라이브 쓰기 보호 적용",
                ["Settings.ProtectSystemDiskHelp"] = "OS 부팅 볼륨(일반적으로 C:)의 포맷, 파티션 삭제, 암호화 삭제 작업을 방지합니다.",
                ["Settings.DoubleConfirm"] = "삭제 전 이중 확인 요구",
                ["Settings.DoubleConfirmHelp"] = "디스크 삭제 작업을 시작하기 전에 수동 확인 체크와 확인 절차를 강제합니다.",
                ["Settings.AutoCertificates"] = "삭제 인증서 자동 생성 및 로컬 백업",
                ["Settings.AutoCertificatesHelp"] = "성공 시 서명된 삭제 증명서(HTML 인증서와 JSON 메타데이터)를 로컬 저장소에 기록합니다.",
                ["Settings.PreferencesSection"] = "전역 환경 설정 및 인터페이스",
                ["Settings.TemperatureUnit"] = "온도 표시 단위:",
                ["Settings.Celsius"] = "섭씨 (°C)",
                ["Settings.Fahrenheit"] = "화씨 (°F)",
                ["Settings.Language"] = "애플리케이션 언어:",
                ["Settings.LanguageHelp"] = "시스템 표시 언어를 설정합니다",
                ["Settings.RefreshInterval"] = "WMI 스토리지 새로고침 간격:",
                ["Settings.RefreshIntervalHelp"] = "드라이브 지표 갱신 주기를 설정합니다",
                ["Settings.UpdateChannel"] = "소프트웨어 업데이트 채널:",
                ["Settings.UpdateChannelHelp"] = "배포 안정성 채널을 선택합니다",
                ["Settings.Save"] = "전역 설정 저장",
                ["Settings.SystemInfo"] = "시스템 정보",
                ["Settings.SoftwareVersion"] = "소프트웨어 버전",
                ["Settings.LicenseSubscription"] = "라이선스 구독",
                ["Settings.LicenseExpiration"] = "라이선스 만료",
                ["Settings.LicensedOrganization"] = "라이선스 사용자",
                ["Settings.CheckUpdates"] = "소프트웨어 업데이트 확인",
                ["Settings.LocalInstallation"] = "로컬 설치",
                ["Settings.NotEnforced"] = "적용 안 함",
                ["Settings.SavedTitle"] = "설정 저장됨",
                ["Settings.SavedMessage"] = "전역 설정 저장 위치:",
                ["Settings.UpdateTitle"] = "소프트웨어 업데이트",
                ["Settings.NoManifest"] = "업데이트 매니페스트가 구성되어 있지 않습니다.",
                ["Settings.PlaceManifest"] = "배포 매니페스트를 다음 위치에 배치하세요:",
                ["Settings.ManifestChannelMismatch"] = "업데이트 매니페스트 채널이 선택한 채널과 다릅니다.",
                ["Settings.UpdateAvailable"] = "사용 가능한 업데이트:",
                ["Settings.ReleaseDate"] = "릴리스 날짜:",
                ["Settings.Download"] = "다운로드:",
                ["Settings.NoNewerRelease"] = "구성된 매니페스트에서 더 새로운 릴리스를 찾지 못했습니다.",
                ["Settings.Current"] = "현재:",
                ["Settings.Manifest"] = "매니페스트:",
                ["Settings.UpdateFailed"] = "업데이트 확인 실패:"
            }
        };

        private string _language = English;

        public static LocalizationService Instance { get; } = new();

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Language => _language;

        public string this[string key] => Translate(key);

        public IReadOnlyList<string> SupportedLanguages { get; } = new[] { English, Korean };

        public void Initialize(GlobalSettings settings)
        {
            SetLanguage(settings.SelectedLanguage);
        }

        public void SetLanguage(string language)
        {
            if (!_resources.ContainsKey(language))
            {
                language = English;
            }

            if (_language == language)
            {
                return;
            }

            _language = language;
            CultureInfo.CurrentUICulture = language == Korean ? new CultureInfo("ko-KR") : new CultureInfo("en-US");
            OnPropertyChanged(nameof(Language));
            OnPropertyChanged("Item[]");
        }

        public string Translate(string key)
        {
            if (_resources.TryGetValue(_language, out var active) && active.TryGetValue(key, out string? value))
            {
                return value;
            }

            return _resources[English].TryGetValue(key, out string? fallback) ? fallback : key;
        }

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
