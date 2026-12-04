using System;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace AnilAndonV2.Communication
{
    public interface IPlcClient : IDisposable
    {
        bool IsConnected { get; }
        string LastError { get; }
        bool Connect();
        bool CheckConnection();
        bool TryReadDevice(string deviceName, out int value);
        void ClosePLC();
    }

    /// <summary>
    /// Direct Mitsubishi FX5U MC Protocol 3E binary client over Ethernet/TCP.
    /// Replaces MX Component ActUtlType COM. Supports D word devices and
    /// M/X/Y bit devices for the project's production counters and downtime inputs.
    /// </summary>
    public sealed class PLCconnection : IPlcClient
    {
        private readonly string ipAddress;
        private readonly int port;
        private readonly int timeoutMs;
        private readonly object sync = new object();
        private TcpClient client;
        private NetworkStream stream;
        
        public bool IsConnected { get; private set; }
        public string LastError { get; private set; }

        public PLCconnection(string ipAddress, int port = 5007, int timeoutMs = 2500)
        {
            this.ipAddress = (ipAddress ?? string.Empty).Trim();
            this.port = port;
            this.timeoutMs = Math.Max(250, timeoutMs);
        }

        public bool Connect()
        {
            lock (sync)
            {
                CloseInternal();
                if (string.IsNullOrWhiteSpace(ipAddress) || port < 1 || port > 65535)
                {
                    LastError = "PLC IP address or TCP port is not configured.";
                    IsConnected = false;
                    return false;
                }

                try
                {
                    var tcp = new TcpClient();
                    tcp.NoDelay = true;
                    tcp.ReceiveTimeout = timeoutMs;
                    tcp.SendTimeout = timeoutMs;

                    var connectTask = tcp.ConnectAsync(ipAddress, port);
                    connectTask.ContinueWith(t => { var _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);

                    if (!connectTask.Wait(timeoutMs))
                    {
                        try { tcp.Dispose(); } catch { }
                        LastError = "TCP connection timed out after " + timeoutMs + " ms.";
                        IsConnected = false;
                        return false;
                    }

                    client = tcp;
                    stream = tcp.GetStream();
                    stream.ReadTimeout = timeoutMs;
                    stream.WriteTimeout = timeoutMs;
                    IsConnected = true;
                    LastError = string.Empty;
                    return true;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    CloseInternal();
                    return false;
                }
            }
        }

        public bool CheckConnection()
        {
            lock (sync)
            {
                if (stream == null || client == null || !client.Connected)
                {
                    IsConnected = false;
                    return false;
                }

                try
                {
                    var socket = client.Client;
                    if (socket != null && socket.Connected)
                    {
                        // Check if remote peer cleanly closed the connection (FIN packet)
                        if (socket.Poll(0, SelectMode.SelectRead))
                        {
                            byte[] buff = new byte[1];
                            if (socket.Available == 0 && socket.Receive(buff, SocketFlags.Peek) == 0)
                            {
                                CloseInternal();
                                return false;
                            }
                        }
                        return true;
                    }
                }
                catch
                {
                    CloseInternal();
                    return false;
                }

                return IsConnected;
            }
        }

        /// <summary>
        /// Reads one configured PLC device. D devices return a 16-bit word;
        /// M/X/Y devices return 0 or 1.
        /// </summary>
        public bool TryReadDevice(string address, out int value)
        {
            value = 0;
            lock (sync)
            {
                try
                {
                    if (stream == null || client == null || !client.Connected)
                    {
                        LastError = "PLC TCP connection is not open.";
                        IsConnected = false;
                        return false;
                    }

                    DeviceAddress device = ParseAddress(address);
                    bool bitDevice = device.IsBitDevice;
                    byte[] request = BuildReadRequest(device, bitDevice);
                    stream.Write(request, 0, request.Length);

                    byte[] header = ReadExact(stream, 9);
                    if (header[0] != 0xD0 || header[1] != 0x00)
                        throw new IOException("Invalid MC Protocol response subheader.");

                    int responseLength = header[7] | (header[8] << 8);
                    if (responseLength < 2 || responseLength > 4096)
                        throw new IOException("Invalid MC Protocol response length: " + responseLength);

                    byte[] payload = ReadExact(stream, responseLength);
                    int endCode = payload[0] | (payload[1] << 8);
                    if (endCode != 0)
                    {
                        // The PLC is connected and replied, but this particular device address was rejected.
                        // We must NOT tear down the whole TCP socket; simply report read failure for this device.
                        LastError = "PLC returned MC Protocol end code 0x" + endCode.ToString("X4");
                        IsConnected = true;
                        value = 0;
                        return false;
                    }

                    if (bitDevice)
                    {
                        if (payload.Length < 3) throw new IOException("PLC bit response is incomplete.");
                        // MC Protocol binary bit data is packed in 4-bit units.
                        value = (payload[2] & 0xF0) == 0x10 ? 1 : 0;
                    }
                    else
                    {
                        if (payload.Length < 4) throw new IOException("PLC word response is incomplete.");
                        value = payload[2] | (payload[3] << 8);
                    }

                    IsConnected = true;
                    LastError = string.Empty;
                    return true;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    IsConnected = false;
                    value = 0;
                    CloseInternal();
                    return false;
                }
            }
        }

        public int ReadDevice(string address)
        {
            int value;
            return TryReadDevice(address, out value) ? value : 0;
        }

        /// <summary>
        /// Writes one D word or one M/X/Y bit using MC Protocol 3E.
        /// Retained for compatibility with the previous wrapper API.
        /// </summary>
        public void WriteDevice(string address, int value)
        {
            lock (sync)
            {
                try
                {
                    if (stream == null || client == null || !client.Connected)
                        throw new IOException("PLC is not connected.");

                    DeviceAddress device = ParseAddress(address);
                    byte[] request = BuildWriteRequest(device, value);
                    stream.Write(request, 0, request.Length);

                    byte[] header = ReadExact(stream, 9);
                    if (header[0] != 0xD0 || header[1] != 0x00)
                        throw new IOException("Invalid MC Protocol write response.");
                    int responseLength = header[7] | (header[8] << 8);
                    byte[] payload = ReadExact(stream, responseLength);
                    int endCode = payload.Length >= 2 ? payload[0] | (payload[1] << 8) : -1;
                    if (endCode != 0)
                        throw new IOException("PLC write failed. MC end code=0x" + endCode.ToString("X4"));
                    IsConnected = true;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    IsConnected = false;
                    CloseInternal();
                }
            }
        }

        private byte[] BuildReadRequest(DeviceAddress device, bool bitDevice)
        {
            // 3E binary request: 5000, route, request length, monitoring timer,
            // command 0401 (batch read), subcommand 0000 word / 0001 bit.
            byte[] data = new byte[12];
            data[0] = 0x08; data[1] = 0x00;             // monitoring timer: 2 seconds
            data[2] = 0x01; data[3] = 0x04;             // command 0401
            data[4] = bitDevice ? (byte)0x01 : (byte)0x00;
            data[5] = 0x00;                             // subcommand
            data[6] = (byte)(device.Number & 0xFF);
            data[7] = (byte)((device.Number >> 8) & 0xFF);
            data[8] = (byte)((device.Number >> 16) & 0xFF);
            data[9] = device.Code;
            ushort points = 1;
            data[10] = (byte)(points & 0xFF);
            data[11] = (byte)(points >> 8);
            return BuildFrame(data);
        }

        private byte[] BuildWriteRequest(DeviceAddress device, int value)
        {
            bool bitDevice = device.IsBitDevice;
            byte[] data = new byte[bitDevice ? 13 : 14];
            data[0] = 0x08; data[1] = 0x00;
            data[2] = 0x01; data[3] = 0x14;             // command 1401
            data[4] = bitDevice ? (byte)0x01 : (byte)0x00;
            data[5] = 0x00;
            data[6] = (byte)(device.Number & 0xFF);
            data[7] = (byte)((device.Number >> 8) & 0xFF);
            data[8] = (byte)((device.Number >> 16) & 0xFF);
            data[9] = device.Code;
            data[10] = 0x01; data[11] = 0x00;          // one point
            if (bitDevice)
                data[12] = (byte)(value != 0 ? 0x10 : 0x00);
            else
            {
                data[12] = (byte)(value & 0xFF);
                data[13] = (byte)((value >> 8) & 0xFF);
            }
            return BuildFrame(data);
        }

        private byte[] BuildFrame(byte[] requestData)
        {
            byte[] frame = new byte[9 + requestData.Length];
            frame[0] = 0x50; frame[1] = 0x00;           // 3E frame
            frame[2] = 0x00;                            // network number
            frame[3] = 0xFF;                            // PC number
            frame[4] = 0xFF; frame[5] = 0x03;           // module I/O number
            frame[6] = 0x00;                            // station number
            frame[7] = (byte)(requestData.Length & 0xFF);
            frame[8] = (byte)(requestData.Length >> 8);
            Buffer.BlockCopy(requestData, 0, frame, 9, requestData.Length);
            return frame;
        }

        private static DeviceAddress ParseAddress(string address)
        {
            if (string.IsNullOrWhiteSpace(address))
                throw new ArgumentException("PLC device address is empty.");

            string text = address.Trim().ToUpperInvariant();
            int i = 0;
            while (i < text.Length && char.IsLetter(text[i])) i++;
            if (i == 0 || i == text.Length)
                throw new ArgumentException("Invalid PLC device address: " + address);

            string prefix = text.Substring(0, i);
            int number;
            if (!int.TryParse(text.Substring(i), NumberStyles.Integer, CultureInfo.InvariantCulture, out number) ||
                number < 0 || number > 0xFFFFFF)
                throw new ArgumentException("Invalid PLC device number: " + address);

            byte code;
            bool bit;
            switch (prefix)
            {
                case "D": code = 0xA8; bit = false; break;
                case "M": code = 0x90; bit = true; break;
                case "X": code = 0x9C; bit = true; break;
                case "Y": code = 0x9D; bit = true; break;
                default: throw new NotSupportedException("Unsupported FX5U device type '" + prefix +
                    "'. Supported devices: D, M, X, Y.");
            }
            return new DeviceAddress(number, code, bit);
        }

        private static byte[] ReadExact(NetworkStream network, int length)
        {
            byte[] buffer = new byte[length];
            int offset = 0;
            while (offset < length)
            {
                int read = network.Read(buffer, offset, length - offset);
                if (read <= 0) throw new EndOfStreamException("PLC closed the MC Protocol connection.");
                offset += read;
            }
            return buffer;
        }

        private void CloseInternal()
        {
            try { stream?.Close(); } catch { }
            try { client?.Close(); } catch { }
            stream = null;
            client = null;
            IsConnected = false;
        }

        public void ClosePLC()
        {
            lock (sync) CloseInternal();
        }

        public void Dispose() { ClosePLC(); }

        private sealed class DeviceAddress
        {
            public int Number { get; }
            public byte Code { get; }
            public bool IsBitDevice { get; }
            public DeviceAddress(int number, byte code, bool isBitDevice)
            {
                Number = number; Code = code; IsBitDevice = isBitDevice;
            }
        }
    }
}
