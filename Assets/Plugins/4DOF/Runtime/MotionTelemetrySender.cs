using System;
using System.IO.MemoryMappedFiles;
using System.Threading;

namespace _4DOF
{
    public sealed class MotionTelemetrySender : IDisposable
    {
        public const string MapName = "2DOFMemoryDataGrabber";

        public const int SendIntervalMs = 20;

        public MotionTelemetryData Data { get; } = new MotionTelemetryData();

        private Thread _thread;
        private volatile bool _running;

        public void Start()
        {
            if (_thread != null)
            {
                return;
            }

            _running = true;
            _thread = new Thread(Loop) { IsBackground = true, Name = "4DOF telemetry sender" };
            _thread.Start();
        }

        public void Stop()
        {
            if (_thread == null)
            {
                return;
            }

            _running = false;
            _thread.Join(SendIntervalMs * 10);
            _thread = null;
        }

        public void Dispose() => Stop();

        private void Loop()
        {
            var buffer = new double[MotionTelemetryData.ChannelCount];
            var size = sizeof(double) * MotionTelemetryData.ChannelCount;

            using var file = MemoryMappedFile.CreateOrOpen(MapName, size);
            using var accessor = file.CreateViewAccessor(0, size);

            while (_running)
            {
                Data.CopyTo(buffer);
                accessor.WriteArray(0, buffer, 0, buffer.Length);
                Thread.Sleep(SendIntervalMs);
            }

            Array.Clear(buffer, 0, buffer.Length);
            accessor.WriteArray(0, buffer, 0, buffer.Length);
            accessor.Flush();
        }
    }
}
