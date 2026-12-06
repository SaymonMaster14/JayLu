using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using JayLu.Models;
using Microsoft.Win32;

namespace JayLu.Services;

/// <summary>Lê a máquina local (WMI) para a recomendação.</summary>
public static class HardwareProbe
{
    public static Hardware Read()
    {
        (string name, int vram) = Gpu();
        var (cpu, cores) = Cpu();

        return new Hardware
        {
            GpuName = name,
            GpuVramMb = vram,
            CpuName = cpu,
            CpuCores = cores,
            RamMb = RamMb(),
            OsVersion = Environment.OSVersion.Version.ToString(),
            HasRayTracing = name.Contains("RTX", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Radeon RX 6", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Radeon RX 7", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Radeon RX 9", StringComparison.OrdinalIgnoreCase),
        };
    }

    static (string, int) Gpu()
    {
        string best = string.Empty;
        long vram = 0;
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController");
            foreach (var o in searcher.Get())
            {
                var name = o["Name"] as string ?? string.Empty;
                var ram = o["AdapterRAM"] is { } r ? Convert.ToInt64(r) : 0L;
                // Ignora adaptadores virtuais e de exibição remota.
                if (name.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("Parsec", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("Basic Display", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("USB Mobile", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (ram >= vram)
                {
                    vram = ram;
                    best = name;
                }
            }
        }
        catch (ManagementException)
        {
        }

        // Win32_VideoController mente acima de 4 GB (campo de 32 bits):
        // o registro traz a memória real do adaptador.
        var real = RegistryVram(best);
        var mb = real > 0 ? real : (int)(vram / (1024 * 1024));
        return (best, mb);
    }

    /// <summary>A memória real do adaptador, do registro do driver.</summary>
    static int RegistryVram(string gpuName)
    {
        if (string.IsNullOrWhiteSpace(gpuName)) return 0;
        try
        {
            using var video = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Video");
            if (video is null) return 0;
            foreach (var id in video.GetSubKeyNames())
            {
                using var key = video.OpenSubKey($@"{id}\0000");
                if (key is null) continue;
                var desc = key.GetValue("DriverDesc") as string;
                if (!string.Equals(desc, gpuName, StringComparison.OrdinalIgnoreCase)) continue;
                if (key.GetValue("HardwareInformation.qwMemorySize") is not { } raw) continue;
                var bytes = raw switch
                {
                    long l => l,
                    int i => i,
                    byte[] b when b.Length >= 8 => BitConverter.ToInt64(b, 0),
                    _ => 0,
                };
                if (bytes > 0) return (int)(bytes / (1024 * 1024));
            }
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
        }
        return 0;
    }

    static (string, int) Cpu()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores FROM Win32_Processor");
            foreach (var o in searcher.Get())
                return (o["Name"] as string ?? string.Empty, Convert.ToInt32(o["NumberOfCores"] ?? 0));
        }
        catch (ManagementException)
        {
        }
        return (string.Empty, Environment.ProcessorCount);
    }

    static int RamMb()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
            foreach (var o in searcher.Get())
                return (int)(Convert.ToInt64(o["TotalPhysicalMemory"] ?? 0L) / (1024 * 1024));
        }
        catch (ManagementException)
        {
        }
        return 0;
    }

    /// <summary>Se o perfil de shader heap da NVIDIA já foi aplicado (evita 0x887A0005).</summary>
    public static bool ShaderHeapApplied()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\0000");
            return key?.GetValue("ShaderHeapSize") is not null
                || key?.GetValue("D3D12ShaderHeap") is not null;
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    [DllImport("kernel32.dll")]
    static extern ulong GetTickCount64();
}
