# 7장. 고급 주제와 베스트 프랙티스

## 7.1 멀티스레딩: .NET Task vs C++ std::thread

### 7.1.1 C# Task 기반 비동기 프로그래밍

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;

public class TaskBasedAsync
{
    // async/await - 고수준 추상화
    public async Task<int> ProcessDataAsync()
    {
        // I/O 바운드 작업
        await Task.Delay(1000);

        // CPU 바운드 작업
        int result = await Task.Run(() =>
        {
            int sum = 0;
            for (int i = 0; i < 1_000_000; i++)
                sum += i;
            return sum;
        });

        return result;
    }

    // 병렬 처리
    public async Task ProcessBatchAsync(int[] data)
    {
        // 병렬 ForEach
        Parallel.ForEach(data, new ParallelOptions { MaxDegreeOfParallelism = 4 },
            item =>
            {
                // 각 항목 처리
                Thread.Sleep(10);
            });

        // 또는 PLINQ
        var results = data
            .AsParallel()
            .WithDegreeOfParallelism(4)
            .Select(x => x * 2)
            .ToArray();
    }

    // 채널 기반 생산자-소비자
    public async Task ProducerConsumerAsync()
    {
        var channel = System.Threading.Channels.Channel.CreateBounded<int>(100);

        // 생산자
        var producer = Task.Run(async () =>
        {
            for (int i = 0; i < 1000; i++)
            {
                await channel.Writer.WriteAsync(i);
            }
            channel.Writer.Complete();
        });

        // 소비자
        var consumer = Task.Run(async () =>
        {
            await foreach (var item in channel.Reader.ReadAllAsync())
            {
                // 처리
                await Task.Delay(1);
            }
        });

        await Task.WhenAll(producer, consumer);
    }
}
```

### 7.1.2 C++ std::thread와 동기화

```cpp
#include <thread>
#include <mutex>
#include <condition_variable>
#include <queue>
#include <vector>
#include <iostream>

class ProducerConsumer
{
public:
    ProducerConsumer(int capacity) : capacity_(capacity), done_(false) {}

    void produce(int count)
    {
        for (int i = 0; i < count; ++i)
        {
            std::unique_lock<std::mutex> lock(mutex_);

            // 큐가 가득 찬 경우 대기
            not_full_.wait(lock, [this] { return queue_.size() < capacity_ || done_; });

            if (done_)
                break;

            queue_.push(i);
            not_empty_.notify_one();
        }

        {
            std::lock_guard<std::mutex> lock(mutex_);
            done_ = true;
        }
        not_empty_.notify_all();
    }

    void consume()
    {
        while (true)
        {
            std::unique_lock<std::mutex> lock(mutex_);

            // 큐가 비어있고 아직 끝나지 않은 경우 대기
            not_empty_.wait(lock, [this] { return !queue_.empty() || done_; });

            if (queue_.empty() && done_)
                break;

            int item = queue_.front();
            queue_.pop();
            not_full_.notify_one();

            lock.unlock();

            // 처리
            std::this_thread::sleep_for(std::chrono::milliseconds(1));
        }
    }

    void run()
    {
        std::thread producer(&ProducerConsumer::produce, this, 1000);

        std::vector<std::thread> consumers;
        for (int i = 0; i < 4; ++i)
        {
            consumers.emplace_back(&ProducerConsumer::consume, this);
        }

        producer.join();
        for (auto& consumer : consumers)
        {
            consumer.join();
        }
    }

private:
    std::queue<int> queue_;
    std::mutex mutex_;
    std::condition_variable not_empty_;
    std::condition_variable not_full_;
    size_t capacity_;
    bool done_;
};
```

### 7.1.3 C++ std::jthread (C++20)

```cpp
#include <thread>
#include <stop_token>
#include <chrono>

void interruptible_worker(std::stop_token stoken)
{
    while (!stoken.stop_requested())
    {
        // 작업 수행
        std::this_thread::sleep_for(std::chrono::milliseconds(100));

        if (stoken.stop_requested())
        {
            // 정리 작업
            break;
        }
    }
}

void UseJThread()
{
    std::jthread worker(interruptible_worker);

    // 2초 후 중지 요청
    std::this_thread::sleep_for(std::chrono::seconds(2));
    worker.request_stop();  // 중지 요청

    // worker가 자동으로 join됨 (RAII)
}
```

### 7.1.4 비교: Task vs Thread

| 특성 | C# Task | C++ std::thread |
|------|---------|-----------------|
| **추상화 수준** | 높음 (스레드 풀) | 낮음 (OS 스레드) |
| **생성 비용** | 낮음 | 높음 |
| **동기화** | async/await, SemaphoreSlim | mutex, condition_variable |
| **취소** | CancellationToken | stop_token (C++20) |
| **예외 처리** | Task 내부 전파 | 별도 처리 필요 |

## 7.2 SIMD 최적화

### 7.2.1 .NET Intrinsics (System.Runtime.Intrinsics)

```csharp
using System;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

public unsafe class SIMDOptimization
{
    // 스칼라 버전
    public void AddArraysScalar(float[] a, float[] b, float[] result)
    {
        for (int i = 0; i < a.Length; i++)
        {
            result[i] = a[i] + b[i];
        }
    }

    // AVX2 벡터화 버전 (8 floats at once)
    public void AddArraysAVX2(float[] a, float[] b, float[] result)
    {
        if (!Avx.IsSupported)
        {
            AddArraysScalar(a, b, result);
            return;
        }

        int vectorSize = Vector256<float>.Count;  // 8
        int i = 0;

        fixed (float* pA = a, pB = b, pResult = result)
        {
            // SIMD 루프 (8개씩)
            for (; i <= a.Length - vectorSize; i += vectorSize)
            {
                Vector256<float> va = Avx.LoadVector256(pA + i);
                Vector256<float> vb = Avx.LoadVector256(pB + i);
                Vector256<float> vr = Avx.Add(va, vb);
                Avx.Store(pResult + i, vr);
            }
        }

        // 남은 요소 처리
        for (; i < a.Length; i++)
        {
            result[i] = a[i] + b[i];
        }
    }

    // 복잡한 SIMD: 이미지 밝기 조절
    public void AdjustBrightnessAVX2(byte[] pixels, float factor)
    {
        if (!Avx2.IsSupported)
        {
            AdjustBrightnessScalar(pixels, factor);
            return;
        }

        int vectorSize = Vector256<byte>.Count;  // 32
        int i = 0;

        // factor를 byte로 변환 (0.0 ~ 2.0 → 0 ~ 255)
        Vector256<byte> factorVec = Vector256.Create((byte)(factor * 128));

        fixed (byte* pPixels = pixels)
        {
            for (; i <= pixels.Length - vectorSize; i += vectorSize)
            {
                Vector256<byte> v = Avx.LoadVector256(pPixels + i);

                // 포화 덧셈 (오버플로 방지)
                Vector256<byte> result = Avx2.AddSaturate(v, factorVec);

                Avx.Store(pPixels + i, result);
            }
        }

        // 남은 요소
        for (; i < pixels.Length; i++)
        {
            int value = pixels[i] + (int)(factor * 128);
            pixels[i] = (byte)Math.Clamp(value, 0, 255);
        }
    }

    private void AdjustBrightnessScalar(byte[] pixels, float factor)
    {
        for (int i = 0; i < pixels.Length; i++)
        {
            int value = pixels[i] + (int)(factor * 128);
            pixels[i] = (byte)Math.Clamp(value, 0, 255);
        }
    }
}
```

### 7.2.2 C++ SIMD (AVX2)

```cpp
#include <immintrin.h>
#include <cstdint>
#include <algorithm>

class SIMDOptimizationCpp
{
public:
    // AVX2 벡터 덧셈
    void addArraysAVX2(const float* a, const float* b, float* result, size_t length)
    {
        size_t i = 0;
        const size_t vectorSize = 8;  // AVX2 처리량

        // SIMD 루프
        for (; i + vectorSize <= length; i += vectorSize)
        {
            __m256 va = _mm256_loadu_ps(a + i);
            __m256 vb = _mm256_loadu_ps(b + i);
            __m256 vr = _mm256_add_ps(va, vb);
            _mm256_storeu_ps(result + i, vr);
        }

        // 남은 요소
        for (; i < length; ++i)
        {
            result[i] = a[i] + b[i];
        }
    }

    // 이미지 밝기 조절 (AVX2)
    void adjustBrightnessAVX2(uint8_t* pixels, size_t length, float factor)
    {
        size_t i = 0;
        const size_t vectorSize = 32;  // 32 bytes

        __m256i factorVec = _mm256_set1_epi8(static_cast<int8_t>(factor * 128));

        for (; i + vectorSize <= length; i += vectorSize)
        {
            __m256i v = _mm256_loadu_si256(reinterpret_cast<__m256i*>(pixels + i));
            __m256i result = _mm256_adds_epu8(v, factorVec);  // 포화 덧셈
            _mm256_storeu_si256(reinterpret_cast<__m256i*>(pixels + i), result);
        }

        // 남은 요소
        for (; i < length; ++i)
        {
            int value = pixels[i] + static_cast<int>(factor * 128);
            pixels[i] = std::clamp(value, 0, 255);
        }
    }

    // 고급: FMA (Fused Multiply-Add)
    void fma(const float* a, const float* b, const float* c, float* result, size_t length)
    {
        // result = a * b + c
        size_t i = 0;
        const size_t vectorSize = 8;

        for (; i + vectorSize <= length; i += vectorSize)
        {
            __m256 va = _mm256_loadu_ps(a + i);
            __m256 vb = _mm256_loadu_ps(b + i);
            __m256 vc = _mm256_loadu_ps(c + i);
            __m256 vr = _mm256_fmadd_ps(va, vb, vc);  // a * b + c (한 명령)
            _mm256_storeu_ps(result + i, vr);
        }

        for (; i < length; ++i)
        {
            result[i] = a[i] * b[i] + c[i];
        }
    }
};
```

### 7.2.3 성능 비교

```csharp
[MemoryDiagnoser]
public class SIMDBenchmark
{
    private float[] _a;
    private float[] _b;
    private float[] _result;

    [Params(1000, 10000, 100000)]
    public int Size { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _a = new float[Size];
        _b = new float[Size];
        _result = new float[Size];

        Random.Shared.NextBytes(MemoryMarshal.AsBytes<float>(_a));
        Random.Shared.NextBytes(MemoryMarshal.AsBytes<float>(_b));
    }

    [Benchmark(Baseline = true)]
    public void Scalar()
    {
        var opt = new SIMDOptimization();
        opt.AddArraysScalar(_a, _b, _result);
    }

    [Benchmark]
    public void AVX2()
    {
        var opt = new SIMDOptimization();
        opt.AddArraysAVX2(_a, _b, _result);
    }
}

// 예상 결과:
// | Method | Size   | Mean      | Speedup |
// |------- |------- |----------:|--------:|
// | Scalar | 100000 | 45.00 μs  | 1.0x    |
// | AVX2   | 100000 |  6.50 μs  | 6.9x    |
```

## 7.3 예외 처리 전략

### 7.3.1 C# CLR 예외

```csharp
public class ExceptionHandling
{
    // 표준 예외 처리
    public void StandardException()
    {
        try
        {
            throw new InvalidOperationException("Something went wrong");
        }
        catch (InvalidOperationException ex)
        {
            Console.WriteLine($"Caught: {ex.Message}");
            throw;  // 재throw
        }
        finally
        {
            // 항상 실행
        }
    }

    // 네이티브 예외 포착
    [DllImport("NativeLib.dll")]
    private static extern void NativeFunctionThatMightThrow();

    public void CatchNativeException()
    {
        try
        {
            NativeFunctionThatMightThrow();
        }
        catch (SEHException ex)  // Structured Exception Handling
        {
            Console.WriteLine($"Native exception: 0x{ex.ErrorCode:X}");
        }
    }

    // 커스텀 예외 필터 (C# 6+)
    public async Task<string> FetchDataWithRetry(string url)
    {
        int retries = 3;

        for (int i = 0; i < retries; i++)
        {
            try
            {
                return await FetchDataAsync(url);
            }
            catch (HttpRequestException ex) when (i < retries - 1)
            {
                // 재시도 (마지막 시도에서는 예외 전파)
                await Task.Delay(1000 * (i + 1));
            }
        }

        throw new InvalidOperationException("All retries failed");
    }

    private Task<string> FetchDataAsync(string url) => Task.FromResult("");
}
```

### 7.3.2 C++ 예외

```cpp
#include <exception>
#include <stdexcept>
#include <iostream>

class CustomException : public std::exception
{
public:
    explicit CustomException(const std::string& message)
        : message_(message)
    {
    }

    const char* what() const noexcept override
    {
        return message_.c_str();
    }

private:
    std::string message_;
};

void ThrowExample()
{
    try
    {
        throw CustomException("Something went wrong");
    }
    catch (const CustomException& ex)
    {
        std::cout << "Caught: " << ex.what() << std::endl;
        throw;  // 재throw
    }
    catch (const std::exception& ex)
    {
        // 기본 예외
    }
    catch (...)
    {
        // 모든 예외
    }
}

// noexcept 최적화
void FastFunction() noexcept
{
    // 예외를 던지지 않음을 보장
    // 컴파일러가 최적화 가능
}

// C++23: std::expected (예외 대신)
#include <expected>

std::expected<int, std::string> divide(int a, int b)
{
    if (b == 0)
        return std::unexpected("Division by zero");
    return a / b;
}

void UseExpected()
{
    auto result = divide(10, 2);
    if (result)
    {
        std::cout << "Result: " << *result << std::endl;
    }
    else
    {
        std::cout << "Error: " << result.error() << std::endl;
    }
}
```

### 7.3.3 C++/C# 경계에서 예외 처리

```cpp
// C++ DLL
extern "C" __declspec(dllexport)
int ProcessData(const char* data, int length, char* errorBuffer, int errorBufferSize)
{
    try
    {
        // C++ 코드 실행
        if (length <= 0)
            throw std::invalid_argument("Invalid length");

        // 처리...
        return 0;  // 성공
    }
    catch (const std::exception& ex)
    {
        // C# 쪽에 에러 메시지 전달
        snprintf(errorBuffer, errorBufferSize, "%s", ex.what());
        return -1;  // 실패
    }
    catch (...)
    {
        snprintf(errorBuffer, errorBufferSize, "Unknown error");
        return -1;
    }
}
```

```csharp
// C# 래퍼
public class NativeWrapper
{
    [DllImport("NativeLib.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int ProcessData(
        [MarshalAs(UnmanagedType.LPStr)] string data,
        int length,
        [Out] StringBuilder errorBuffer,
        int errorBufferSize);

    public void SafeProcessData(string data)
    {
        var errorBuffer = new StringBuilder(256);

        int result = ProcessData(data, data.Length, errorBuffer, errorBuffer.Capacity);

        if (result != 0)
        {
            throw new InvalidOperationException($"Native error: {errorBuffer}");
        }
    }
}
```

## 7.4 디버깅 도구와 프로파일러

### 7.4.1 C# 디버깅 도구

| 도구 | 용도 |
|------|------|
| **Visual Studio Debugger** | 브레이크포인트, 스텝 실행, Watch |
| **dnSpy** | 디컴파일, 런타임 편집 |
| **dotTrace** | 성능 프로파일링 |
| **dotMemory** | 메모리 프로파일링 |
| **PerfView** | ETW 기반 분석 |
| **WinDbg** | 크래시 덤프 분석 |

### 7.4.2 C++ 디버깅 도구

| 도구 | 용도 |
|------|------|
| **GDB** | Linux 디버거 |
| **LLDB** | macOS/Linux 디버거 |
| **Visual Studio Debugger** | Windows C++ 디버거 |
| **Valgrind** | 메모리 오류 탐지 |
| **AddressSanitizer** | 메모리 안전성 검사 |
| **Intel VTune** | 성능 분석 |
| **perf** | Linux 프로파일링 |

### 7.4.3 혼합 디버깅 (Mixed-Mode)

```xml
<!-- .NET 프로젝트에서 네이티브 디버깅 활성화 -->
<PropertyGroup>
  <DebugType>full</DebugType>
  <DebugSymbols>true</DebugSymbols>
</PropertyGroup>
```

**Visual Studio 설정**:
1. 프로젝트 속성 → 디버그 → 디버거 형식 → "혼합(관리 및 네이티브)"
2. F5로 디버깅 시작
3. C# 코드와 C++ 코드 모두에 브레이크포인트 설정 가능

## 7.5 베스트 프랙티스 요약

### 7.5.1 성능 체크리스트

```csharp
// ✅ DO
public class GoodPractices
{
    // 1. ArrayPool 사용
    private readonly ArrayPool<byte> _pool = ArrayPool<byte>.Shared;

    public void ProcessData()
    {
        byte[] buffer = _pool.Rent(1024);
        try
        {
            // 처리
        }
        finally
        {
            _pool.Return(buffer);
        }
    }

    // 2. Span<T> 활용
    public void ParseData(ReadOnlySpan<byte> data)
    {
        // 제로카피 파싱
    }

    // 3. ValueTask for hot path
    public ValueTask<int> GetCachedValueAsync(int key)
    {
        if (_cache.TryGetValue(key, out int value))
            return new ValueTask<int>(value);  // 동기 완료

        return SlowPathAsync(key);
    }

    private Dictionary<int, int> _cache = new();

    private async ValueTask<int> SlowPathAsync(int key)
    {
        await Task.Delay(100);
        return 42;
    }
}
```

### 7.5.2 안전성 체크리스트

```csharp
// ✅ DO
public class SafetyPractices
{
    // 1. IDisposable 구현
    public class ResourceHolder : IDisposable
    {
        private IntPtr _handle;
        private bool _disposed = false;

        public void Dispose()
        {
            if (_disposed) return;

            if (_handle != IntPtr.Zero)
            {
                FreeNativeResource(_handle);
                _handle = IntPtr.Zero;
            }

            _disposed = true;
            GC.SuppressFinalize(this);
        }

        ~ResourceHolder() => Dispose();

        [DllImport("native.dll")]
        private static extern void FreeNativeResource(IntPtr handle);
    }

    // 2. 경계 검사
    public unsafe void SafeAccess(byte* ptr, int length, int index)
    {
        if (ptr == null)
            throw new ArgumentNullException(nameof(ptr));
        if (index < 0 || index >= length)
            throw new ArgumentOutOfRangeException(nameof(index));

        ptr[index] = 255;
    }

    // 3. CancellationToken 지원
    public async Task LongRunningOperationAsync(CancellationToken ct)
    {
        for (int i = 0; i < 1000; i++)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Delay(10, ct);
        }
    }
}
```

---

**다음 장 예고**: 8장에서는 실전 프로젝트 케이스 스터디를 통해 지금까지 배운 모든 내용을 종합적으로 적용합니다.
