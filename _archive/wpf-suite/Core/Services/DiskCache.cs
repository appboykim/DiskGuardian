using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DiskGuardian.Core.Models;

namespace DiskGuardian.Core.Services
{
    /// <summary>
    /// App-wide singleton that fetches disk info once on startup (background thread)
    /// and serves cached results to all ViewModels. Callers await GetDisksAsync()
    /// which returns immediately after the first fetch completes.
    /// </summary>
    public sealed class DiskCache
    {
        public static readonly DiskCache Instance = new();

        private readonly DiskService _diskService = new();
        private List<DiskInfo>? _cache;
        private readonly SemaphoreSlim _lock = new(1, 1);
        private Task<List<DiskInfo>>? _warmupTask;

        private DiskCache() { }

        // Called once from App.OnStartup — fires WMI on a background thread
        // so the window can appear before the data is ready.
        public void BeginWarmup()
        {
            _warmupTask = Task.Run(() => _diskService.GetDisks());
            _warmupTask.ContinueWith(t =>
            {
                if (!t.IsFaulted) _cache = t.Result;
            }, TaskScheduler.Default);
        }

        // All ViewModels call this. First caller waits for warmup; subsequent
        // callers return the in-memory cache instantly.
        public async Task<List<DiskInfo>> GetDisksAsync()
        {
            if (_cache != null) return _cache;

            await _lock.WaitAsync();
            try
            {
                if (_cache != null) return _cache;

                if (_warmupTask != null)
                {
                    _cache = await _warmupTask;
                }
                else
                {
                    _cache = await Task.Run(() => _diskService.GetDisks());
                }

                return _cache;
            }
            finally
            {
                _lock.Release();
            }
        }

        // Force a fresh WMI scan (called after format/delete/resize operations)
        public async Task<List<DiskInfo>> RefreshAsync()
        {
            await _lock.WaitAsync();
            try
            {
                _cache = await Task.Run(() => _diskService.GetDisks());
                return _cache;
            }
            finally
            {
                _lock.Release();
            }
        }
    }
}
