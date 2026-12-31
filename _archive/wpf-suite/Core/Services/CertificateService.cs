using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using DiskGuardian.Core.Models;

namespace DiskGuardian.Core.Services
{
    public class CertificateService
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        private readonly string _certificateDirectory;

        public CertificateService()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            _certificateDirectory = Path.Combine(appData, "DiskGuardian", "Certificates");
        }

        public string CertificateDirectory => _certificateDirectory;

        public IReadOnlyList<WipeCertificate> ReadAll()
        {
            if (!Directory.Exists(_certificateDirectory))
            {
                return Array.Empty<WipeCertificate>();
            }

            var certificates = new List<WipeCertificate>();
            foreach (string path in Directory.EnumerateFiles(_certificateDirectory, "*.json"))
            {
                try
                {
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    var certificate = JsonSerializer.Deserialize<WipeCertificate>(json, JsonOptions);
                    if (certificate != null)
                    {
                        // Verify signature to detect tampering
                        string expectedSig = CreateSignature(certificate);
                        if (!string.IsNullOrWhiteSpace(certificate.SignatureKey) &&
                            !certificate.SignatureKey.Equals(expectedSig, StringComparison.Ordinal))
                        {
                            certificate.VerificationStatus = "SIGNATURE MISMATCH - certificate may have been tampered with";
                        }

                        certificates.Add(certificate);
                    }
                }
                catch
                {
                    // Skip unreadable certificate files; audit logging covers operation events.
                }
            }

            return certificates.OrderByDescending(c => c.SanitizedDate).ToList();
        }

        public WipeCertificate CreateForErase(DiskInfo disk, string eraseMethod)
        {
            Directory.CreateDirectory(_certificateDirectory);

            var certificate = new WipeCertificate
            {
                CertificateId = $"DG-CERT-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{disk.Index}",
                SanitizedDate = DateTime.UtcNow,
                DriveModel = disk.Model,
                DriveSerial = disk.SerialNumber,
                CapacityText = disk.SizeBytesText,
                EraseMethod = eraseMethod,
                OperatorName = Environment.UserName,
                VerificationStatus = "COMMAND COMPLETED - hardware verification not available",
                DiskIndex = disk.Index,
                DeviceId = disk.DeviceId
            };

            certificate.SignatureKey = CreateSignature(certificate);

            string path = GetJsonPath(certificate.CertificateId);
            string json = JsonSerializer.Serialize(certificate, JsonOptions);
            File.WriteAllText(path, json, Encoding.UTF8);

            return certificate;
        }

        public string ExportDataset(string? outputPath = null)
        {
            Directory.CreateDirectory(_certificateDirectory);
            outputPath ??= Path.Combine(_certificateDirectory, $"sanitization_dataset_{DateTime.UtcNow:yyyyMMdd_HHmmss}.json");

            string json = JsonSerializer.Serialize(ReadAll(), JsonOptions);
            File.WriteAllText(outputPath, json, Encoding.UTF8);
            return outputPath;
        }

        public string ExportHtml(WipeCertificate certificate, string? outputPath = null)
        {
            Directory.CreateDirectory(_certificateDirectory);
            outputPath ??= Path.Combine(_certificateDirectory, $"{certificate.CertificateId}.html");
            // Verify signature before export
            string expectedSig = CreateSignature(certificate);
            bool isTampered = !string.IsNullOrWhiteSpace(certificate.SignatureKey) &&
                              !certificate.SignatureKey.Equals(expectedSig, StringComparison.Ordinal);

            string html = $$"""
                <!doctype html>
                <html lang="en">
                <head>
                  <meta charset="utf-8">
                  <title>{{Html(certificate.CertificateId)}}</title>
                  <style>
                    body { font-family: Segoe UI, Arial, sans-serif; margin: 48px; color: #17202a; }
                    .cert { border: 2px solid #17202a; padding: 36px; max-width: 860px; }
                    h1 { margin: 0 0 6px; font-size: 26px; }
                    h2 { margin: 0 0 28px; font-size: 15px; letter-spacing: 0; color: #4b5563; }
                    table { width: 100%; border-collapse: collapse; margin: 24px 0; }
                    td { border-bottom: 1px solid #d1d5db; padding: 11px 8px; vertical-align: top; }
                    td:first-child { width: 230px; font-weight: 700; color: #374151; }
                    .sig { margin-top: 32px; padding: 16px; background: #f3f4f6; font-family: Consolas, monospace; word-break: break-all; }
                    .note { margin-top: 22px; color: #6b7280; font-size: 12px; }
                  </style>
                </head>
                <body>
                  <section class="cert">
                    <h1>Data Sanitization Certificate</h1>
                    <h2>DiskGuardian Storage Security Center</h2>
                    <table>
                      <tr><td>Certificate ID</td><td>{{Html(certificate.CertificateId)}}</td></tr>
                      <tr><td>Sanitization Time</td><td>{{certificate.SanitizedDate:yyyy-MM-dd HH:mm:ss}}</td></tr>
                      <tr><td>Target Disk</td><td>Disk {{certificate.DiskIndex}} - {{Html(certificate.DriveModel)}}</td></tr>
                      <tr><td>Serial Number</td><td>{{Html(certificate.DriveSerial)}}</td></tr>
                      <tr><td>Device ID</td><td>{{Html(certificate.DeviceId)}}</td></tr>
                      <tr><td>Capacity</td><td>{{Html(certificate.CapacityText)}}</td></tr>
                      <tr><td>Erase Method</td><td>{{Html(certificate.EraseMethod)}}</td></tr>
                      <tr><td>Verification Status</td><td>{{Html(isTampered ? "⚠ SIGNATURE MISMATCH - certificate may have been tampered with" : certificate.VerificationStatus)}}</td></tr>
                      <tr><td>Operator</td><td>{{Html(certificate.OperatorName)}}</td></tr>
                    </table>
                    <div class="sig">SHA-256 Signature: {{Html(certificate.SignatureKey)}}</div>
                    <p class="note">This certificate records successful completion of the storage command. Hardware-level readback verification depends on the selected method and device capability.</p>
                  </section>
                </body>
                </html>
                """;

            File.WriteAllText(outputPath, html, Encoding.UTF8);
            return outputPath;
        }

        private string GetJsonPath(string certificateId)
        {
            return Path.Combine(_certificateDirectory, certificateId + ".json");
        }

        private static string CreateSignature(WipeCertificate certificate)
        {
            string payload = string.Join("|",
                certificate.CertificateId,
                certificate.SanitizedDate.ToUniversalTime().ToString("O"),
                certificate.DriveModel,
                certificate.DriveSerial,
                certificate.CapacityText,
                certificate.EraseMethod,
                certificate.OperatorName,
                certificate.VerificationStatus,
                certificate.DiskIndex,
                certificate.DeviceId);

            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
            return "SHA256:" + Convert.ToHexString(hash).ToLowerInvariant();
        }

        private static string Html(string value)
        {
            return HtmlEncoder.Default.Encode(value ?? string.Empty);
        }
    }
}
