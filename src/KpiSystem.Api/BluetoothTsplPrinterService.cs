using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace KpiSystem.Api;

public sealed record TsplPrintResult(bool Success, int BytesSent, string? ErrorMessage);

public static class BluetoothMacParser
{
    public static bool TryParse(string? rawMac, out ulong address)
    {
        address = 0;
        if (string.IsNullOrWhiteSpace(rawMac))
        {
            return false;
        }

        var builder = new StringBuilder(12);
        foreach (var ch in rawMac)
        {
            if (ch is ':' or '-' or ' ')
            {
                continue;
            }

            if (!Uri.IsHexDigit(ch))
            {
                return false;
            }

            builder.Append(ch);
        }

        if (builder.Length != 12)
        {
            return false;
        }

        return ulong.TryParse(
            builder.ToString(),
            NumberStyles.HexNumber,
            CultureInfo.InvariantCulture,
            out address);
    }

    public static string FormatNormalized(ulong address)
    {
        var hex = address.ToString("X12", CultureInfo.InvariantCulture);
        return $"{hex[..2]}:{hex[2..4]}:{hex[4..6]}:{hex[6..8]}:{hex[8..10]}:{hex[10..12]}";
    }
}

public sealed class BluetoothTsplPrinterService
{
    private const ushort AfBth = 32;
    private const int SockStream = 1;
    private const int BthProtoRfcomm = 3;
    private const int SolSocket = 0xFFFF;
    private const int SoSndTimeo = 0x1005;
    private const int SoRcvTimeo = 0x1006;
    private const int SocketTimeoutMs = 5000;
    private const int SdSend = 1;
    public const int MaxTsplLength = 8192;
    private static readonly IntPtr InvalidSocket = new(-1);
    private static readonly Guid SerialPortProfileGuid = new("00001101-0000-1000-8000-00805f9b34fb");

    private readonly SemaphoreSlim _printLock = new(1, 1);

    public bool IsSupported => OperatingSystem.IsWindows();

    public async Task<TsplPrintResult> PrintAsync(
        string bluetoothMac,
        string tsplContent,
        CancellationToken cancellationToken = default)
    {
        if (!IsSupported)
        {
            return new TsplPrintResult(false, 0, "Прямий Bluetooth RFCOMM друк доступний лише на Windows-хості.");
        }

        if (!BluetoothMacParser.TryParse(bluetoothMac, out var bluetoothAddress))
        {
            return new TsplPrintResult(false, 0, "Некоректна MAC-адреса Bluetooth-принтера (потрібно 12 hex-символів).");
        }

        if (string.IsNullOrWhiteSpace(tsplContent))
        {
            return new TsplPrintResult(false, 0, "Порожній вміст TSPL-етикетки.");
        }

        if (tsplContent.Length > MaxTsplLength)
        {
            return new TsplPrintResult(false, 0, $"Перевищено максимальний розмір TSPL ({MaxTsplLength} символів).");
        }

        var payload = Encoding.ASCII.GetBytes(tsplContent);
        await _printLock.WaitAsync(cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await Task.Run(() => SendViaWinsockRfcomm(bluetoothAddress, payload, cancellationToken), cancellationToken);
        }
        finally
        {
            _printLock.Release();
        }
    }

    private static TsplPrintResult SendViaWinsockRfcomm(ulong bluetoothAddress, byte[] payload, CancellationToken cancellationToken)
    {
        var startupResult = WSAStartup(0x0202, out _);
        if (startupResult != 0)
        {
            return new TsplPrintResult(false, 0, $"WSAStartup завершився з помилкою {startupResult}.");
        }

        try
        {
            var attempts = new[]
            {
                (ServiceId: SerialPortProfileGuid, Port: 0u, Name: "SPP_SDP"),
                (ServiceId: Guid.Empty, Port: 1u, Name: "RFCOMM_1")
            };

            var errors = new List<string>();
            var addressSize = Marshal.SizeOf<SockAddrBth>();

            foreach (var attempt in attempts)
            {
                var socketHandle = socket(AfBth, SockStream, BthProtoRfcomm);
                if (socketHandle == InvalidSocket)
                {
                    errors.Add($"{attempt.Name}:socket={WSAGetLastError()}");
                    continue;
                }

                try
                {
                    var timeoutMs = SocketTimeoutMs;
                    setsockopt(socketHandle, SolSocket, SoSndTimeo, ref timeoutMs, sizeof(int));
                    setsockopt(socketHandle, SolSocket, SoRcvTimeo, ref timeoutMs, sizeof(int));

                    var sockAddr = new SockAddrBth
                    {
                        AddressFamily = AfBth,
                        BluetoothAddress = bluetoothAddress,
                        ServiceClassId = attempt.ServiceId,
                        Port = attempt.Port
                    };

                    if (connect(socketHandle, ref sockAddr, addressSize) != 0)
                    {
                        errors.Add($"{attempt.Name}:connect={WSAGetLastError()}");
                        continue;
                    }

                    var totalSent = 0;
                    while (totalSent < payload.Length)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var remaining = payload.Length - totalSent;
                        var chunk = new byte[remaining];
                        Buffer.BlockCopy(payload, totalSent, chunk, 0, remaining);
                        var sent = send(socketHandle, chunk, remaining, 0);
                        if (sent <= 0)
                        {
                            return new TsplPrintResult(
                                false,
                                totalSent,
                                $"Помилка передачі TSPL ({attempt.Name}:send={WSAGetLastError()}).");
                        }

                        totalSent += sent;
                    }

                    shutdown(socketHandle, SdSend);
                    Thread.Sleep(150);
                    return new TsplPrintResult(true, totalSent, null);
                }
                finally
                {
                    closesocket(socketHandle);
                }
            }

            return new TsplPrintResult(
                false,
                0,
                $"Не вдалося підключитися до Bluetooth-принтера ({string.Join(", ", errors)}).");
        }
        finally
        {
            WSACleanup();
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct SockAddrBth
    {
        public ushort AddressFamily;
        public ulong BluetoothAddress;
        public Guid ServiceClassId;
        public uint Port;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WsaData
    {
        public ushort wVersion;
        public ushort wHighVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
        public string szDescription;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 129)]
        public string szSystemStatus;
        public ushort iMaxSockets;
        public ushort iMaxUdpDg;
        public IntPtr lpVendorInfo;
    }

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern int WSAStartup(ushort wVersionRequested, out WsaData lpWSAData);

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern int WSACleanup();

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern int WSAGetLastError();

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern IntPtr socket(int af, int type, int protocol);

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern int connect(IntPtr s, ref SockAddrBth name, int namelen);

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern int send(IntPtr s, byte[] buf, int len, int flags);

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern int setsockopt(IntPtr s, int level, int optname, ref int optval, int optlen);

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern int shutdown(IntPtr s, int how);

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern int closesocket(IntPtr s);
}
