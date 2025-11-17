# 6장. 메모리 관리 심화

C++과 C#의 메모리 관리 철학은 근본적으로 다릅니다. 이 장에서는 두 언어를 함께 사용할 때의 메모리 관리 전략, 누수 탐지, 성능 최적화를 다룹니다.

## 6.1 메모리 관리 철학 비교

### 6.1.1 C++ RAII (Resource Acquisition Is Initialization)

```cpp
// C++ - RAII 패턴
class FileHandler
{
public:
    FileHandler(const std::string& filename)
        : file_(fopen(filename.c_str(), "r"))
    {
        if (!file_)
            throw std::runtime_error("Failed to open file");
    }

    ~FileHandler()
    {
        // 소멸자에서 자동 정리
        if (file_)
        {
            fclose(file_);
            file_ = nullptr;
        }
    }

    // 복사 금지
    FileHandler(const FileHandler&) = delete;
    FileHandler& operator=(const FileHandler&) = delete;

    // 이동 허용
    FileHandler(FileHandler&& other) noexcept
        : file_(other.file_)
    {
        other.file_ = nullptr;
    }

    FILE* get() const { return file_; }

private:
    FILE* file_;
};

// 사용
void ReadFile()
{
    FileHandler file("data.txt");
    // 파일 작업...
}  // 스코프를 벗어나면 자동으로 fclose 호출
```

### 6.1.2 C# IDisposable 패턴

```csharp
// C# - IDisposable 패턴
public class FileHandler : IDisposable
{
    private FileStream? _stream;
    private bool _disposed = false;

    public FileHandler(string filename)
    {
        _stream = new FileStream(filename, FileMode.Open);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        if (disposing)
        {
            // 관리되는 리소스 해제
            _stream?.Dispose();
        }

        // 비관리 리소스 해제 (있다면)

        _disposed = true;
    }

    ~FileHandler()
    {
        // Finalizer (GC가 호출)
        Dispose(false);
    }
}

// 사용
void ReadFile()
{
    using var file = new FileHandler("data.txt");
    // 파일 작업...
}  // using 블록을 벗어나면 Dispose 자동 호출
```

### 6.1.3 비교표

| 특성 | C++ RAII | C# IDisposable |
|------|----------|----------------|
| **자동 정리** | ✅ 스코프 벗어날 때 즉시 | ⚠️ using 사용 시 또는 GC |
| **결정성** | ✅ 예측 가능 | ⚠️ Finalizer는 비결정적 |
| **오버헤드** | ❌ 없음 | ⚠️ GC 추적 |
| **복잡도** | 중간 | 높음 (Dispose 패턴) |
| **누수 위험** | 중간 (수동 관리) | 낮음 (GC가 관리) |

## 6.2 스택 vs 힙 메모리

### 6.2.1 C++ 메모리 레이아웃

```cpp
void MemoryLayout()
{
    // 스택 할당 - 빠름, 자동 해제
    int stackValue = 42;
    std::array<int, 100> stackArray;

    // 힙 할당 - 느림, 수동 관리 필요
    int* heapValue = new int(42);
    delete heapValue;  // 명시적 해제

    // 스마트 포인터 - RAII로 자동 관리
    std::unique_ptr<int> smartHeap = std::make_unique<int>(42);
    // 스코프를 벗어나면 자동 delete

    // 대용량 데이터는 힙에
    std::vector<int> dynamicArray;  // 내부적으로 힙 사용
    dynamicArray.resize(1'000'000);
}
```

### 6.2.2 C# 메모리 레이아웃

```csharp
void MemoryLayout()
{
    // 값 타입 - 스택 할당 (작은 경우)
    int stackValue = 42;
    Point stackStruct = new Point { X = 10, Y = 20 };

    // 참조 타입 - 힙 할당
    string heapString = "Hello";
    List<int> heapList = new List<int>();

    // stackalloc - 스택 할당 (unsafe)
    Span<int> stackArray = stackalloc int[100];

    // 대용량 데이터 - LOH (Large Object Heap)
    byte[] largeArray = new byte[85_000];  // ≥85KB는 LOH
}

struct Point  // 값 타입
{
    public int X;
    public int Y;
}
```

### 6.2.3 메모리 할당 성능 비교

```csharp
using BenchmarkDotNet.Attributes;

[MemoryDiagnoser]
public class AllocationBenchmark
{
    [Benchmark(Baseline = true)]
    public void HeapAllocation()
    {
        var data = new byte[1024];  // 힙 할당
    }

    [Benchmark]
    public unsafe void StackAllocation()
    {
        Span<byte> data = stackalloc byte[1024];  // 스택 할당
    }

    [Benchmark]
    public unsafe void NativeAllocation()
    {
        byte* data = (byte*)NativeMemory.Alloc(1024);
        NativeMemory.Free(data);
    }
}

// 결과:
// | Method            | Mean     | Allocated |
// |------------------ |---------:|----------:|
// | HeapAllocation    |  12.5 ns |    1024 B |
// | StackAllocation   |   2.0 ns |       0 B |
// | NativeAllocation  |  45.0 ns |       0 B |
```

## 6.3 C#과 C++ 간 메모리 공유

### 6.3.1 GCHandle로 C# 객체 고정

```csharp
using System.Runtime.InteropServices;

public unsafe class GCHandleExample
{
    [DllImport("NativeLib.dll")]
    private static extern void ProcessData(byte* data, int length);

    public void ShareManagedArray()
    {
        byte[] managedArray = new byte[1024];

        // ❌ 나쁜 예: GC가 이동시킬 수 있음
        // fixed는 블록 내에서만 유효

        // ✅ 좋은 예: GCHandle로 핀닝
        GCHandle handle = GCHandle.Alloc(managedArray, GCHandleType.Pinned);
        try
        {
            IntPtr ptr = handle.AddrOfPinnedObject();
            ProcessData((byte*)ptr, managedArray.Length);

            // 네이티브 함수가 비동기라면 계속 핀 상태 유지 가능
        }
        finally
        {
            handle.Free();  // 핀 해제
        }
    }

    // ✅ 더 나은 방법: fixed 사용 (동기 호출)
    public void ShareManagedArrayBetter()
    {
        byte[] managedArray = new byte[1024];

        fixed (byte* ptr = managedArray)
        {
            ProcessData(ptr, managedArray.Length);
        }  // 자동으로 핀 해제
    }
}
```

### 6.3.2 네이티브 메모리를 C#으로 래핑

```csharp
using System;
using System.Runtime.InteropServices;

public unsafe class NativeBuffer : IDisposable
{
    private byte* _nativePtr;
    private int _size;
    private bool _disposed = false;

    public NativeBuffer(int size)
    {
        _size = size;
        _nativePtr = (byte*)NativeMemory.Alloc((nuint)size);
    }

    public Span<byte> AsSpan()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(NativeBuffer));

        return new Span<byte>(_nativePtr, _size);
    }

    public IntPtr Pointer
    {
        get
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(NativeBuffer));
            return (IntPtr)_nativePtr;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        if (_nativePtr != null)
        {
            NativeMemory.Free(_nativePtr);
            _nativePtr = null;
        }

        _disposed = true;
    }

    ~NativeBuffer()
    {
        Dispose();
    }
}

// 사용
void UseNativeBuffer()
{
    using var buffer = new NativeBuffer(1024);

    // C# Span으로 안전하게 사용
    Span<byte> span = buffer.AsSpan();
    span[0] = 42;

    // C++ 함수에 전달
    NativeFunction(buffer.Pointer, 1024);
}

[DllImport("NativeLib.dll")]
static extern void NativeFunction(IntPtr data, int size);
```

## 6.4 가비지 컬렉터 깊이 이해

### 6.4.1 GC 세대 (Generational GC)

```csharp
public class GCExample
{
    public void UnderstandGenerations()
    {
        // Gen 0: 단기 객체 (대부분 여기서 수집됨)
        var temp = new byte[100];

        // Gen 1: 중기 객체 (Gen 0 수집에서 살아남음)
        var medium = new byte[100];
        GC.Collect(0);  // Gen 0 수집

        // Gen 2: 장기 객체 (여러 번 살아남음)
        var longLived = new byte[100];
        GC.Collect(1);  // Gen 0, 1 수집

        Console.WriteLine($"temp: Gen {GC.GetGeneration(temp)}");
        Console.WriteLine($"medium: Gen {GC.GetGeneration(medium)}");
        Console.WriteLine($"longLived: Gen {GC.GetGeneration(longLived)}");

        // LOH (Large Object Heap): ≥85KB 객체
        var large = new byte[85_000];
        Console.WriteLine($"large: Gen {GC.GetGeneration(large)}");  // Gen 2
    }

    public void GCPressure()
    {
        // ❌ 나쁜 예: GC 압력 높음
        for (int i = 0; i < 10_000; i++)
        {
            byte[] buffer = new byte[1024];
            // 처리...
        }  // 10,000개 객체가 Gen 0에 쌓임 → GC 빈번

        // ✅ 좋은 예: 객체 재사용
        byte[] reusableBuffer = new byte[1024];
        for (int i = 0; i < 10_000; i++)
        {
            Array.Clear(reusableBuffer);
            // 처리...
        }  // GC 압력 최소
    }
}
```

### 6.4.2 GC 모드

```xml
<!-- .csproj 또는 runtimeconfig.json -->
<PropertyGroup>
  <!-- Server GC: 멀티코어 서버용 (처리량 우선) -->
  <ServerGarbageCollection>true</ServerGarbageCollection>

  <!-- Concurrent GC: 응답성 우선 (기본값) -->
  <ConcurrentGarbageCollection>true</ConcurrentGarbageCollection>

  <!-- Retained Memory Limit: GC 힙 크기 제한 -->
  <GarbageCollectionHeapHardLimit>2000000000</GarbageCollectionHeapHardLimit>
</PropertyGroup>
```

```csharp
// 런타임에 GC 정보 확인
public void CheckGCMode()
{
    Console.WriteLine($"Is Server GC: {GCSettings.IsServerGC}");
    Console.WriteLine($"Latency Mode: {GCSettings.LatencyMode}");
    Console.WriteLine($"LOH Compaction: {GCSettings.LargeObjectHeapCompactionMode}");

    // 지연 시간 최소화 모드 (게임, 실시간 시스템)
    GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
}
```

## 6.5 메모리 누수 탐지

### 6.5.1 C++ 메모리 누수 탐지

**Visual Studio 메모리 디버거**:
```cpp
#define _CRTDBG_MAP_ALLOC
#include <cstdlib>
#include <crtdbg.h>

int main()
{
    _CrtSetDbgFlag(_CRTDBG_ALLOC_MEM_DF | _CRTDBG_LEAK_CHECK_DF);

    // 메모리 누수!
    int* leak = new int[100];

    return 0;
}  // 프로그램 종료 시 누수 보고
```

**Valgrind (Linux)**:
```bash
# 메모리 누수 탐지
valgrind --leak-check=full --show-leak-kinds=all ./myprogram

# 출력 예:
# ==12345== 400 bytes in 1 blocks are definitely lost
# ==12345==    at 0x4C2E0EF: operator new[](unsigned long)
# ==12345==    by 0x400A3C: main
```

**AddressSanitizer (ASan)**:
```bash
# CMake로 빌드
cmake -DCMAKE_CXX_FLAGS="-fsanitize=address -g" ..
make

# 실행 시 자동으로 메모리 오류 탐지
./myprogram
```

### 6.5.2 C# 메모리 누수 탐지

**dotMemory / PerfView**:
```csharp
// 메모리 누수 패턴 1: 이벤트 핸들러 미제거
public class LeakyPublisher
{
    public event EventHandler? DataReceived;

    public void TriggerEvent()
    {
        DataReceived?.Invoke(this, EventArgs.Empty);
    }
}

public class LeakySubscriber
{
    private LeakyPublisher _publisher;

    public LeakySubscriber(LeakyPublisher publisher)
    {
        _publisher = publisher;
        _publisher.DataReceived += OnDataReceived;
        // ❌ Dispose에서 이벤트 해제 안함!
    }

    private void OnDataReceived(object? sender, EventArgs e)
    {
        // 처리...
    }
}

// ✅ 수정: 이벤트 해제
public class FixedSubscriber : IDisposable
{
    private LeakyPublisher _publisher;

    public FixedSubscriber(LeakyPublisher publisher)
    {
        _publisher = publisher;
        _publisher.DataReceived += OnDataReceived;
    }

    public void Dispose()
    {
        _publisher.DataReceived -= OnDataReceived;  // 이벤트 해제
    }

    private void OnDataReceived(object? sender, EventArgs e)
    {
        // 처리...
    }
}
```

**메모리 누수 패턴 2: 네이티브 리소스 미해제**:
```csharp
public class LeakyNativeWrapper
{
    private IntPtr _nativeHandle;

    public LeakyNativeWrapper()
    {
        _nativeHandle = CreateNativeResource();
        // ❌ Dispose 패턴 미구현!
    }

    [DllImport("native.dll")]
    private static extern IntPtr CreateNativeResource();

    [DllImport("native.dll")]
    private static extern void FreeNativeResource(IntPtr handle);
}

// ✅ 수정: Dispose 패턴 구현
public class FixedNativeWrapper : IDisposable
{
    private IntPtr _nativeHandle;
    private bool _disposed = false;

    public FixedNativeWrapper()
    {
        _nativeHandle = CreateNativeResource();
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        if (_nativeHandle != IntPtr.Zero)
        {
            FreeNativeResource(_nativeHandle);
            _nativeHandle = IntPtr.Zero;
        }

        _disposed = true;
    }

    ~FixedNativeWrapper()
    {
        Dispose(false);
    }

    [DllImport("native.dll")]
    private static extern IntPtr CreateNativeResource();

    [DllImport("native.dll")]
    private static extern void FreeNativeResource(IntPtr handle);
}
```

## 6.6 커스텀 메모리 할당자

### 6.6.1 C++ 커스텀 할당자

```cpp
// Arena 할당자: 대량 할당 후 한 번에 해제
template<size_t Size>
class ArenaAllocator
{
public:
    ArenaAllocator()
        : buffer_(new char[Size]), offset_(0)
    {
    }

    ~ArenaAllocator()
    {
        delete[] buffer_;
    }

    void* allocate(size_t size, size_t alignment = alignof(std::max_align_t))
    {
        size_t padding = (alignment - (offset_ % alignment)) % alignment;
        size_t totalSize = padding + size;

        if (offset_ + totalSize > Size)
            throw std::bad_alloc();

        void* ptr = buffer_ + offset_ + padding;
        offset_ += totalSize;
        return ptr;
    }

    void reset()
    {
        offset_ = 0;  // 모든 할당 무효화
    }

    // 개별 해제 없음!

private:
    char* buffer_;
    size_t offset_;
};

// 사용
void UseArena()
{
    ArenaAllocator<1024 * 1024> arena;  // 1MB

    for (int i = 0; i < 1000; i++)
    {
        int* data = static_cast<int*>(arena.allocate(sizeof(int) * 100));
        // 사용...
    }

    arena.reset();  // 모든 메모리 재사용
}
```

### 6.6.2 C# 커스텀 메모리 풀

```csharp
public class MemoryArena : IDisposable
{
    private readonly int _size;
    private unsafe byte* _buffer;
    private int _offset;
    private bool _disposed = false;

    public unsafe MemoryArena(int size)
    {
        _size = size;
        _buffer = (byte*)NativeMemory.Alloc((nuint)size);
        _offset = 0;
    }

    public unsafe Span<T> Allocate<T>(int count) where T : unmanaged
    {
        int size = sizeof(T) * count;
        int alignment = sizeof(T);

        // 정렬
        int padding = (alignment - (_offset % alignment)) % alignment;
        int totalSize = padding + size;

        if (_offset + totalSize > _size)
            throw new OutOfMemoryException("Arena exhausted");

        byte* ptr = _buffer + _offset + padding;
        _offset += totalSize;

        return new Span<T>(ptr, count);
    }

    public void Reset()
    {
        _offset = 0;
    }

    public unsafe void Dispose()
    {
        if (_disposed)
            return;

        if (_buffer != null)
        {
            NativeMemory.Free(_buffer);
            _buffer = null;
        }

        _disposed = true;
    }

    ~MemoryArena()
    {
        Dispose();
    }
}

// 사용
void UseArena()
{
    using var arena = new MemoryArena(1024 * 1024);  // 1MB

    for (int i = 0; i < 1000; i++)
    {
        Span<int> data = arena.Allocate<int>(100);
        // 사용...
    }

    arena.Reset();  // 재사용
}
```

## 6.7 메모리 프로파일링

### 6.7.1 C++ 프로파일링 도구

| 도구 | 플랫폼 | 용도 |
|------|--------|------|
| **Valgrind** | Linux | 메모리 누수, 오류 탐지 |
| **AddressSanitizer** | All | 버퍼 오버런, Use-after-free |
| **Heaptrack** | Linux | 힙 사용량 분석 |
| **Intel VTune** | All | 성능 프로파일링 |
| **Visual Studio Profiler** | Windows | 통합 프로파일링 |

### 6.7.2 C# 프로파일링 도구

| 도구 | 용도 |
|------|------|
| **dotMemory** | 메모리 누수, 할당 분석 |
| **PerfView** | ETW 기반 프로파일링 |
| **Visual Studio Profiler** | 통합 프로파일링 |
| **BenchmarkDotNet** | 마이크로 벤치마크 |

### 6.7.3 메모리 사용량 모니터링

```csharp
using System.Diagnostics;

public class MemoryMonitor
{
    public void PrintMemoryStats()
    {
        var process = Process.GetCurrentProcess();

        Console.WriteLine($"Working Set: {process.WorkingSet64 / 1024 / 1024} MB");
        Console.WriteLine($"Private Bytes: {process.PrivateMemorySize64 / 1024 / 1024} MB");
        Console.WriteLine($"GC Heap: {GC.GetTotalMemory(false) / 1024 / 1024} MB");

        for (int gen = 0; gen <= GC.MaxGeneration; gen++)
        {
            Console.WriteLine($"Gen {gen} collections: {GC.CollectionCount(gen)}");
        }
    }

    public void MonitorGCEvents()
    {
        // GC 알림 등록
        GC.RegisterForFullGCNotification(10, 10);

        Task.Run(() =>
        {
            while (true)
            {
                GCNotificationStatus status = GC.WaitForFullGCApproach();
                if (status == GCNotificationStatus.Succeeded)
                {
                    Console.WriteLine("Full GC approaching...");
                    // 사전 조치 (예: 캐시 정리)
                }

                status = GC.WaitForFullGCComplete();
                if (status == GCNotificationStatus.Succeeded)
                {
                    Console.WriteLine("Full GC completed.");
                }
            }
        });
    }
}
```

---

**다음 장 예고**: 7장에서는 멀티스레딩, SIMD 최적화, 예외 처리 등 고급 주제를 다룹니다.
