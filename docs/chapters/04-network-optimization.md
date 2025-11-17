# 4장. 네트워크 스트림 통신 최적화

네트워크 통신에서 C#과 C++를 함께 사용하면 속도와 안정성을 극대화할 수 있습니다. 이 장에서는 실시간 스트리밍, 제로카피 전송, 직렬화 전략을 다룹니다.

## 4.1 네트워크 통신의 성능 병목

### 4.1.1 일반적인 병목 지점

| 병목 | 비용 | 해결책 |
|------|------|--------|
| **시스템 콜** | ~1-10μs | 배치 처리, io_uring |
| **메모리 복사** | ~100ns/KB | 제로카피, Span<T> |
| **직렬화/역직렬화** | ~500ns-10μs | MessagePack, FlatBuffers |
| **GC 압력** | ~1-100ms | 객체 풀링, ArrayPool |
| **스레드 전환** | ~10-50μs | async/await, IOCP |

### 4.1.2 C# vs C++ 네트워크 스택

```
┌─────────────────────────────────────────┐
│         애플리케이션 계층                │
├─────────────┬───────────────────────────┤
│   C# Layer  │   C++ Layer               │
├─────────────┼───────────────────────────┤
│ HttpClient  │ libcurl, POCO             │
│ TcpClient   │ Boost.Asio                │
│ Socket      │ Berkeley Sockets          │
├─────────────┴───────────────────────────┤
│      .NET Runtime / Native Runtime       │
├─────────────────────────────────────────┤
│           OS Network Stack               │
│    (Winsock / Berkeley Sockets)          │
└─────────────────────────────────────────┘
```

## 4.2 고성능 TCP 서버 구축

### 4.2.1 C# 비동기 서버

```csharp
using System;
using System.Buffers;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

public class HighPerformanceTcpServer
{
    private readonly TcpListener _listener;
    private readonly ArrayPool<byte> _bufferPool;
    private readonly int _bufferSize = 8192;

    public HighPerformanceTcpServer(int port)
    {
        _listener = new TcpListener(IPAddress.Any, port);
        _bufferPool = ArrayPool<byte>.Shared;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _listener.Start();
        Console.WriteLine($"Server listening on port {((IPEndPoint)_listener.LocalEndpoint).Port}");

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync(cancellationToken);
                _ = HandleClientAsync(client, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        await using (client)
        {
            var stream = client.GetStream();

            // ✅ ArrayPool로 메모리 재사용
            byte[] buffer = _bufferPool.Rent(_bufferSize);
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    // 비동기 수신 (IOCP 활용)
                    int bytesRead = await stream.ReadAsync(buffer.AsMemory(0, _bufferSize), cancellationToken);

                    if (bytesRead == 0)
                        break;  // 연결 종료

                    // 처리 (C++ 라이브러리 호출 가능)
                    await ProcessDataAsync(buffer.AsMemory(0, bytesRead), cancellationToken);

                    // 응답 전송
                    await stream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                }
            }
            finally
            {
                // ✅ 버퍼 반환 (GC 압력 감소)
                _bufferPool.Return(buffer);
            }
        }
    }

    private async Task ProcessDataAsync(Memory<byte> data, CancellationToken cancellationToken)
    {
        // C++ 네이티브 처리 호출 (다음 섹션 참조)
        await Task.Yield();
    }
}
```

### 4.2.2 C++ Boost.Asio 서버

```cpp
#include <boost/asio.hpp>
#include <iostream>
#include <memory>
#include <vector>

using boost::asio::ip::tcp;

class Session : public std::enable_shared_from_this<Session>
{
public:
    Session(tcp::socket socket)
        : socket_(std::move(socket))
    {
    }

    void start()
    {
        do_read();
    }

private:
    void do_read()
    {
        auto self = shared_from_this();
        socket_.async_read_some(
            boost::asio::buffer(buffer_),
            [this, self](boost::system::error_code ec, std::size_t length)
            {
                if (!ec)
                {
                    // 데이터 처리
                    process_data(buffer_.data(), length);

                    // 에코 응답
                    do_write(length);
                }
            });
    }

    void do_write(std::size_t length)
    {
        auto self = shared_from_this();
        boost::asio::async_write(
            socket_,
            boost::asio::buffer(buffer_, length),
            [this, self](boost::system::error_code ec, std::size_t /*length*/)
            {
                if (!ec)
                {
                    do_read();
                }
            });
    }

    void process_data(const char* data, std::size_t length)
    {
        // 고성능 네이티브 처리
        // SIMD, 멀티스레딩 등
    }

    tcp::socket socket_;
    std::array<char, 8192> buffer_;
};

class Server
{
public:
    Server(boost::asio::io_context& io_context, short port)
        : acceptor_(io_context, tcp::endpoint(tcp::v4(), port))
    {
        do_accept();
    }

private:
    void do_accept()
    {
        acceptor_.async_accept(
            [this](boost::system::error_code ec, tcp::socket socket)
            {
                if (!ec)
                {
                    std::make_shared<Session>(std::move(socket))->start();
                }
                do_accept();
            });
    }

    tcp::acceptor acceptor_;
};

// 사용 예
int main()
{
    boost::asio::io_context io_context;
    Server server(io_context, 8080);
    io_context.run();
    return 0;
}
```

## 4.3 C#과 C++ 간 데이터 전송

### 4.3.1 직렬화 전략 비교

| 방식 | 속도 | 크기 | 스키마 진화 | 사용 사례 |
|------|------|------|------------|----------|
| **JSON** | 느림 | 큼 | ✅ | REST API, 디버깅 |
| **MessagePack** | 빠름 | 작음 | ✅ | 범용 |
| **Protocol Buffers** | 빠름 | 작음 | ✅ | gRPC, 마이크로서비스 |
| **FlatBuffers** | 매우 빠름 | 작음 | ⚠️ | 게임, 실시간 |
| **Cap'n Proto** | 매우 빠름 | 작음 | ⚠️ | 초저지연 |
| **Custom Binary** | 최고 | 최소 | ❌ | 성능 크리티컬 |

### 4.3.2 MessagePack (권장)

**C# 코드**:
```csharp
using MessagePack;

[MessagePackObject]
public class VideoFrame
{
    [Key(0)]
    public int FrameNumber { get; set; }

    [Key(1)]
    public long Timestamp { get; set; }

    [Key(2)]
    public int Width { get; set; }

    [Key(3)]
    public int Height { get; set; }

    [Key(4)]
    public byte[] PixelData { get; set; }
}

public class MessagePackExample
{
    public async Task SendFrameAsync(NetworkStream stream, VideoFrame frame)
    {
        // 직렬화 (빠름, ~1μs)
        byte[] serialized = MessagePackSerializer.Serialize(frame);

        // 길이 전송 (4 bytes)
        byte[] lengthBytes = BitConverter.GetBytes(serialized.Length);
        await stream.WriteAsync(lengthBytes);

        // 데이터 전송
        await stream.WriteAsync(serialized);
    }

    public async Task<VideoFrame> ReceiveFrameAsync(NetworkStream stream)
    {
        // 길이 수신
        byte[] lengthBytes = new byte[4];
        await stream.ReadExactlyAsync(lengthBytes);
        int length = BitConverter.ToInt32(lengthBytes);

        // 데이터 수신
        byte[] buffer = ArrayPool<byte>.Shared.Rent(length);
        try
        {
            await stream.ReadExactlyAsync(buffer.AsMemory(0, length));

            // 역직렬화
            return MessagePackSerializer.Deserialize<VideoFrame>(buffer.AsMemory(0, length));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
```

**C++ 코드 (msgpack-c)**:
```cpp
#include <msgpack.hpp>
#include <vector>

struct VideoFrame
{
    int frame_number;
    int64_t timestamp;
    int width;
    int height;
    std::vector<uint8_t> pixel_data;

    MSGPACK_DEFINE(frame_number, timestamp, width, height, pixel_data);
};

class MessagePackCpp
{
public:
    std::vector<uint8_t> serialize(const VideoFrame& frame)
    {
        msgpack::sbuffer buffer;
        msgpack::pack(buffer, frame);
        return std::vector<uint8_t>(buffer.data(), buffer.data() + buffer.size());
    }

    VideoFrame deserialize(const uint8_t* data, size_t size)
    {
        msgpack::object_handle oh = msgpack::unpack(reinterpret_cast<const char*>(data), size);
        return oh.get().as<VideoFrame>();
    }
};
```

### 4.3.3 FlatBuffers (제로카피)

**스키마 정의 (video_frame.fbs)**:
```flatbuffers
namespace VideoStreaming;

table VideoFrame {
  frame_number:int;
  timestamp:long;
  width:int;
  height:int;
  pixel_data:[ubyte];
}

root_type VideoFrame;
```

**C# 코드 (컴파일 후)**:
```csharp
using FlatBuffers;
using VideoStreaming;

public class FlatBuffersExample
{
    public byte[] SerializeFrame(int frameNumber, long timestamp, int width, int height, byte[] pixels)
    {
        var fbb = new FlatBufferBuilder(1024);

        // ✅ 제로카피: 픽셀 데이터 직접 참조
        var pixelVector = VideoFrame.CreatePixelDataVector(fbb, pixels);

        var frame = VideoFrame.CreateVideoFrame(fbb, frameNumber, timestamp, width, height, pixelVector);
        fbb.Finish(frame.Value);

        return fbb.SizedByteArray();
    }

    public unsafe void DeserializeFrame(byte[] data)
    {
        var frame = VideoFrame.GetRootAsVideoFrame(new ByteBuffer(data));

        Console.WriteLine($"Frame: {frame.FrameNumber}");
        Console.WriteLine($"Size: {frame.Width}x{frame.Height}");

        // ✅ 제로카피: 역직렬화 없이 직접 접근
        for (int i = 0; i < frame.PixelDataLength; i++)
        {
            byte pixel = frame.PixelData(i);
            // 처리...
        }
    }
}
```

**C++ 코드**:
```cpp
#include "video_frame_generated.h"
#include <flatbuffers/flatbuffers.h>

class FlatBuffersCpp
{
public:
    std::vector<uint8_t> serialize(int frame_number, int64_t timestamp,
                                   int width, int height,
                                   const std::vector<uint8_t>& pixels)
    {
        flatbuffers::FlatBufferBuilder fbb(1024);

        auto pixel_data = fbb.CreateVector(pixels);
        auto frame = VideoStreaming::CreateVideoFrame(fbb, frame_number, timestamp,
                                                      width, height, pixel_data);
        fbb.Finish(frame);

        return std::vector<uint8_t>(fbb.GetBufferPointer(),
                                    fbb.GetBufferPointer() + fbb.GetSize());
    }

    void deserialize(const uint8_t* data)
    {
        auto frame = VideoStreaming::GetVideoFrame(data);

        // 제로카피 접근
        auto pixels = frame->pixel_data();
        for (size_t i = 0; i < pixels->size(); ++i)
        {
            uint8_t pixel = pixels->Get(i);
            // 처리...
        }
    }
};
```

## 4.4 제로카피 네트워크 프로그래밍

### 4.4.1 PipeReader/PipeWriter (.NET)

```csharp
using System.IO.Pipelines;
using System.Net.Sockets;

public class PipelineExample
{
    public async Task ProcessSocketAsync(Socket socket)
    {
        var pipe = new Pipe();

        // 백그라운드 읽기 작업
        Task reading = FillPipeAsync(socket, pipe.Writer);

        // 파싱 작업
        Task parsing = ParsePipeAsync(pipe.Reader);

        await Task.WhenAll(reading, parsing);
    }

    private async Task FillPipeAsync(Socket socket, PipeWriter writer)
    {
        const int minimumBufferSize = 512;

        while (true)
        {
            // ✅ PipeWriter에서 메모리 빌림 (풀링됨)
            Memory<byte> memory = writer.GetMemory(minimumBufferSize);

            try
            {
                int bytesRead = await socket.ReceiveAsync(memory, SocketFlags.None);

                if (bytesRead == 0)
                    break;

                // ✅ 읽은 만큼 진행
                writer.Advance(bytesRead);
            }
            catch
            {
                break;
            }

            // ✅ 데이터를 Reader에게 플러시
            FlushResult result = await writer.FlushAsync();

            if (result.IsCompleted)
                break;
        }

        await writer.CompleteAsync();
    }

    private async Task ParsePipeAsync(PipeReader reader)
    {
        while (true)
        {
            ReadResult result = await reader.ReadAsync();
            ReadOnlySequence<byte> buffer = result.Buffer;

            // ✅ 제로카피로 메시지 파싱
            while (TryParseMessage(ref buffer, out VideoFrame frame))
            {
                // 메시지 처리
                ProcessFrame(frame);
            }

            // ✅ 소비된 만큼 알림
            reader.AdvanceTo(buffer.Start, buffer.End);

            if (result.IsCompleted)
                break;
        }

        await reader.CompleteAsync();
    }

    private bool TryParseMessage(ref ReadOnlySequence<byte> buffer, out VideoFrame frame)
    {
        frame = null;

        // 최소 4바이트 필요 (길이 헤더)
        if (buffer.Length < 4)
            return false;

        // ✅ 제로카피로 길이 읽기
        Span<byte> lengthBytes = stackalloc byte[4];
        buffer.Slice(0, 4).CopyTo(lengthBytes);
        int messageLength = BitConverter.ToInt32(lengthBytes);

        int totalLength = 4 + messageLength;
        if (buffer.Length < totalLength)
            return false;  // 아직 전체 메시지 도착 안함

        // ✅ 메시지 추출 (복사 없음)
        ReadOnlySequence<byte> messageBuffer = buffer.Slice(4, messageLength);

        // 역직렬화
        frame = MessagePackSerializer.Deserialize<VideoFrame>(messageBuffer);

        // 버퍼 진행
        buffer = buffer.Slice(totalLength);
        return true;
    }

    private void ProcessFrame(VideoFrame frame)
    {
        // C++ 네이티브 처리 호출 가능
    }
}
```

### 4.4.2 C++ 제로카피 (io_uring, Linux)

```cpp
#include <liburing.h>
#include <vector>
#include <span>

class IoUringServer
{
public:
    IoUringServer(int port) : ring_(), port_(port)
    {
        // io_uring 초기화
        io_uring_queue_init(256, &ring_, 0);
    }

    ~IoUringServer()
    {
        io_uring_queue_exit(&ring_);
    }

    void run()
    {
        int server_fd = setup_listening_socket(port_);

        while (true)
        {
            // Accept 준비
            io_uring_sqe* sqe = io_uring_get_sqe(&ring_);
            io_uring_prep_accept(sqe, server_fd, nullptr, nullptr, 0);
            io_uring_submit(&ring_);

            // 완료 대기
            io_uring_cqe* cqe;
            io_uring_wait_cqe(&ring_, &cqe);

            int client_fd = cqe->res;
            io_uring_cqe_seen(&ring_, cqe);

            // 제로카피 읽기
            handle_client(client_fd);
        }
    }

private:
    void handle_client(int fd)
    {
        std::vector<char> buffer(8192);

        while (true)
        {
            // 제로카피 읽기 준비
            io_uring_sqe* sqe = io_uring_get_sqe(&ring_);
            io_uring_prep_read(sqe, fd, buffer.data(), buffer.size(), 0);
            io_uring_submit(&ring_);

            // 완료 대기
            io_uring_cqe* cqe;
            io_uring_wait_cqe(&ring_, &cqe);

            int bytes_read = cqe->res;
            io_uring_cqe_seen(&ring_, cqe);

            if (bytes_read <= 0)
                break;

            // 데이터 처리 (제로카피)
            std::span<char> data(buffer.data(), bytes_read);
            process_data(data);

            // 제로카피 쓰기
            sqe = io_uring_get_sqe(&ring_);
            io_uring_prep_write(sqe, fd, buffer.data(), bytes_read, 0);
            io_uring_submit(&ring_);

            io_uring_wait_cqe(&ring_, &cqe);
            io_uring_cqe_seen(&ring_, cqe);
        }

        close(fd);
    }

    void process_data(std::span<char> data)
    {
        // 고성능 처리
    }

    int setup_listening_socket(int port);

    io_uring ring_;
    int port_;
};
```

## 4.5 메모리 풀링 전략

### 4.5.1 ArrayPool 활용 (C#)

```csharp
using System.Buffers;

public class BufferManager
{
    private readonly ArrayPool<byte> _pool = ArrayPool<byte>.Shared;

    // ❌ 비효율적: 매번 할당
    public void ProcessDataBad()
    {
        for (int i = 0; i < 1000; i++)
        {
            byte[] buffer = new byte[8192];  // GC 압력!
            // 처리...
        }
    }

    // ✅ 효율적: 풀 사용
    public void ProcessDataGood()
    {
        for (int i = 0; i < 1000; i++)
        {
            byte[] buffer = _pool.Rent(8192);
            try
            {
                // 처리...
            }
            finally
            {
                _pool.Return(buffer);  // 재사용
            }
        }
    }

    // ✅ 더 나은 방법: IMemoryOwner<T>
    public void ProcessDataBest()
    {
        for (int i = 0; i < 1000; i++)
        {
            using (IMemoryOwner<byte> owner = MemoryPool<byte>.Shared.Rent(8192))
            {
                Memory<byte> buffer = owner.Memory;
                // 처리...
            }  // 자동 반환
        }
    }
}
```

### 4.5.2 객체 풀링

```csharp
using Microsoft.Extensions.ObjectPool;

public class VideoFramePool
{
    private readonly ObjectPool<VideoFrame> _pool;

    public VideoFramePool()
    {
        var policy = new DefaultPooledObjectPolicy<VideoFrame>();
        _pool = new DefaultObjectPool<VideoFrame>(policy, 100);
    }

    public void ProcessStream()
    {
        // ❌ 나쁜 예: 매번 새 객체 생성
        for (int i = 0; i < 10000; i++)
        {
            var frame = new VideoFrame { PixelData = new byte[1920 * 1080 * 3] };
            // 처리...
        }  // GC 압력 극심!

        // ✅ 좋은 예: 객체 재사용
        for (int i = 0; i < 10000; i++)
        {
            VideoFrame frame = _pool.Get();
            try
            {
                // 처리...
            }
            finally
            {
                _pool.Return(frame);
            }
        }
    }
}
```

## 4.6 C#-C++ 하이브리드 파이프라인

### 실시간 비디오 스트리밍 예제

```csharp
// C# 서버: 네트워크 수신
public class VideoStreamServer
{
    [DllImport("VideoProcessor.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern unsafe void ProcessFrame(byte* pixels, int width, int height);

    public async Task HandleClientAsync(NetworkStream stream)
    {
        var pipe = new Pipe();

        // 1. 네트워크 수신 (C# 비동기)
        Task receiving = ReceiveDataAsync(stream, pipe.Writer);

        // 2. 파싱 및 C++ 처리
        Task processing = ProcessPipelineAsync(pipe.Reader);

        await Task.WhenAll(receiving, processing);
    }

    private async Task ReceiveDataAsync(NetworkStream stream, PipeWriter writer)
    {
        while (true)
        {
            Memory<byte> memory = writer.GetMemory(65536);
            int bytesRead = await stream.ReadAsync(memory);

            if (bytesRead == 0)
                break;

            writer.Advance(bytesRead);
            await writer.FlushAsync();
        }

        await writer.CompleteAsync();
    }

    private async Task ProcessPipelineAsync(PipeReader reader)
    {
        while (true)
        {
            ReadResult result = await reader.ReadAsync();
            ReadOnlySequence<byte> buffer = result.Buffer;

            while (TryParseFrame(ref buffer, out VideoFrame frame))
            {
                // ✅ C++ 네이티브 처리 (제로카피)
                unsafe
                {
                    fixed (byte* ptr = frame.PixelData)
                    {
                        ProcessFrame(ptr, frame.Width, frame.Height);
                    }
                }

                // 처리된 프레임 전송 또는 저장
            }

            reader.AdvanceTo(buffer.Start, buffer.End);

            if (result.IsCompleted)
                break;
        }

        await reader.CompleteAsync();
    }

    private bool TryParseFrame(ref ReadOnlySequence<byte> buffer, out VideoFrame frame)
    {
        // MessagePack 파싱 로직
        frame = null;
        return false;
    }
}
```

```cpp
// C++ DLL: 고성능 이미지 처리
extern "C" {
    __declspec(dllexport)
    void ProcessFrame(unsigned char* pixels, int width, int height)
    {
        // SIMD 벡터화된 처리
        const int total = width * height * 3;

        #pragma omp parallel for
        for (int i = 0; i < total; i += 16)
        {
            // AVX2 SIMD 처리
            __m256i data = _mm256_loadu_si256((__m256i*)(pixels + i));
            __m256i processed = _mm256_adds_epu8(data, _mm256_set1_epi8(10));
            _mm256_storeu_si256((__m256i*)(pixels + i), processed);
        }
    }
}
```

## 4.7 성능 측정 및 최적화

### 4.7.1 네트워크 벤치마크

```csharp
using BenchmarkDotNet.Attributes;

[MemoryDiagnoser]
public class NetworkBenchmark
{
    private byte[] _data;

    [GlobalSetup]
    public void Setup()
    {
        _data = new byte[1024 * 1024];  // 1MB
    }

    [Benchmark(Baseline = true)]
    public void SerializeJson()
    {
        string json = System.Text.Json.JsonSerializer.Serialize(_data);
    }

    [Benchmark]
    public void SerializeMessagePack()
    {
        byte[] result = MessagePackSerializer.Serialize(_data);
    }

    [Benchmark]
    public void SerializeFlatBuffers()
    {
        // FlatBuffers 직렬화
    }
}

// 예상 결과:
// | Method                 | Mean      | Allocated |
// |----------------------- |----------:|----------:|
// | SerializeJson          | 1,200 μs  | 2.5 MB    |
// | SerializeMessagePack   |   150 μs  | 1.1 MB    |
// | SerializeFlatBuffers   |    50 μs  | 1.0 MB    |
```

### 4.7.2 모니터링 도구

```csharp
using System.Diagnostics;

public class NetworkMonitor
{
    private readonly PerformanceCounter _bytesReceivedPerSec;
    private readonly PerformanceCounter _bytesSentPerSec;

    public NetworkMonitor(string networkInterface)
    {
        _bytesReceivedPerSec = new PerformanceCounter(
            "Network Interface",
            "Bytes Received/sec",
            networkInterface);

        _bytesSentPerSec = new PerformanceCounter(
            "Network Interface",
            "Bytes Sent/sec",
            networkInterface);
    }

    public void LogStats()
    {
        float received = _bytesReceivedPerSec.NextValue() / 1024 / 1024;  // MB/s
        float sent = _bytesSentPerSec.NextValue() / 1024 / 1024;

        Console.WriteLine($"Network: ↓{received:F2} MB/s, ↑{sent:F2} MB/s");
    }
}
```

## 4.8 주의사항 및 베스트 프랙티스

### 4.8.1 엔디안 처리

```csharp
// ❌ 위험: 플랫폼 의존적
int value = *(int*)ptr;

// ✅ 안전: 명시적 엔디안 변환
int value = BitConverter.ToInt32(buffer, 0);
if (!BitConverter.IsLittleEndian)
{
    value = BinaryPrimitives.ReverseEndianness(value);
}

// ✅ 또는 BinaryPrimitives 사용
int value = BinaryPrimitives.ReadInt32LittleEndian(buffer);
```

### 4.8.2 네트워크 버퍼 크기 최적화

```csharp
// TCP 소켓 최적화
socket.SendBufferSize = 256 * 1024;      // 256KB
socket.ReceiveBufferSize = 256 * 1024;
socket.NoDelay = true;  // Nagle 알고리즘 비활성화 (실시간용)

// Linux: TCP Fast Open
if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
{
    socket.SetSocketOption(SocketOptionLevel.Tcp, (SocketOptionName)23, 1);
}
```

### 4.8.3 타임아웃 설정

```csharp
var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

try
{
    await stream.ReadAsync(buffer, cts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine("Read timeout");
}
```

---

**다음 장 예고**: 5장에서는 OpenCV 라이브러리를 C#에서 효과적으로 사용하는 방법을 실전 예제와 함께 다룹니다.
