# 3장. C# Unsafe 코드와 포인터 활용

C#에서 `unsafe` 키워드를 사용하면 C++ 수준의 메모리 제어가 가능합니다. 이 장에서는 안전하면서도 고성능을 달성하는 방법을 다룹니다.

## 3.1 Unsafe 코드란?

### 3.1.1 Unsafe 컨텍스트 활성화

**프로젝트 설정 (.csproj)**:
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
```

### 3.1.2 Unsafe의 필요성

| 기능 | Safe C# | Unsafe C# | C++ |
|------|---------|-----------|-----|
| 메모리 직접 접근 | ❌ | ✅ | ✅ |
| 포인터 연산 | ❌ | ✅ | ✅ |
| 스택 할당 | 제한적 | ✅ (`stackalloc`) | ✅ |
| GC 우회 | ❌ | ✅ | N/A |
| 성능 | 좋음 | 최고 | 최고 |
| 타입 안전성 | ✅ | ⚠️ | ❌ |

## 3.2 포인터 기초

### 3.2.1 포인터 선언과 사용

```csharp
unsafe void PointerBasics()
{
    // 1. 정수 포인터
    int value = 42;
    int* ptr = &value;  // 주소 연산자
    Console.WriteLine($"Value: {*ptr}");  // 역참조 연산자
    *ptr = 100;  // 값 수정
    Console.WriteLine($"Modified: {value}");  // 100

    // 2. 포인터 산술 연산
    int[] numbers = { 1, 2, 3, 4, 5 };
    fixed (int* pNumbers = numbers)
    {
        for (int i = 0; i < numbers.Length; i++)
        {
            Console.WriteLine($"numbers[{i}] = {*(pNumbers + i)}");
        }
    }

    // 3. 구조체 포인터
    Point p = new Point { X = 10, Y = 20 };
    Point* pPoint = &p;
    Console.WriteLine($"X: {pPoint->X}, Y: {pPoint->Y}");  // -> 연산자
    pPoint->X = 30;
}

struct Point
{
    public int X;
    public int Y;
}
```

### 3.2.2 Fixed 문 - GC와의 상호작용

```csharp
unsafe void FixedStatement()
{
    byte[] managedArray = new byte[100];

    // ❌ 잘못된 예: GC가 배열을 이동시킬 수 있음
    // byte* ptr = &managedArray[0];  // 컴파일 에러!

    // ✅ 올바른 예: fixed로 메모리 고정
    fixed (byte* ptr = managedArray)
    {
        // 이 블록 안에서는 GC가 managedArray를 이동시키지 않음
        for (int i = 0; i < 100; i++)
        {
            ptr[i] = (byte)i;
        }
    }
    // fixed 블록을 벗어나면 배열이 다시 이동 가능

    // 문자열도 고정 가능
    string text = "Hello";
    fixed (char* pText = text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            Console.Write(pText[i]);
        }
    }
}
```

### 3.2.3 Stackalloc - 스택 메모리 할당

```csharp
unsafe void StackAllocation()
{
    // C++의 int arr[256];과 동일
    int* stackArray = stackalloc int[256];

    for (int i = 0; i < 256; i++)
    {
        stackArray[i] = i * i;
    }

    // 스택 메모리이므로 함수 종료 시 자동 해제
    // delete 불필요!
}

// ✅ C# 7.2+: Span<T>와 함께 사용 (safe 코드!)
void StackAllocationSafe()
{
    Span<int> stackArray = stackalloc int[256];

    for (int i = 0; i < stackArray.Length; i++)
    {
        stackArray[i] = i * i;
    }

    // 경계 검사 자동!
    // stackArray[256] = 10;  // 런타임 에러
}
```

## 3.3 고급 포인터 패턴

### 3.3.1 함수 포인터 (C# 9.0+)

```csharp
unsafe class FunctionPointerExample
{
    // 함수 포인터 타입 정의
    delegate* unmanaged[Cdecl]<int, int, int> addPtr;

    public void UseFunctionPointer()
    {
        // C++ DLL에서 함수 포인터 가져오기
        IntPtr handle = NativeLibrary.Load("MathLib.dll");
        addPtr = (delegate* unmanaged[Cdecl]<int, int, int>)
            NativeLibrary.GetExport(handle, "Add");

        // 함수 포인터 호출
        int result = addPtr(5, 3);
        Console.WriteLine($"5 + 3 = {result}");

        NativeLibrary.Free(handle);
    }

    // 관리되는 함수 포인터
    unsafe delegate*<int, int, int> GetManagedFunctionPointer()
    {
        return &LocalAdd;

        static int LocalAdd(int a, int b) => a + b;
    }
}
```

### 3.3.2 void* - 제네릭 포인터

```csharp
unsafe void GenericPointer()
{
    int intValue = 42;
    double doubleValue = 3.14;

    // void*는 모든 포인터 타입으로 변환 가능
    void* ptr = &intValue;
    Console.WriteLine($"Int: {*(int*)ptr}");

    ptr = &doubleValue;
    Console.WriteLine($"Double: {*(double*)ptr}");

    // void*는 산술 연산 불가 (크기를 알 수 없음)
    // ptr++;  // 컴파일 에러

    // 명시적 캐스팅 후 가능
    byte* bytePtr = (byte*)ptr;
    bytePtr++;  // OK
}
```

### 3.3.3 구조체 포인터와 메모리 레이아웃

```csharp
[StructLayout(LayoutKind.Sequential)]
unsafe struct NativeImage
{
    public int Width;
    public int Height;
    public byte* PixelData;  // 포인터 필드 가능

    public static NativeImage Create(int width, int height)
    {
        NativeImage img;
        img.Width = width;
        img.Height = height;

        // 네이티브 메모리 할당
        img.PixelData = (byte*)NativeMemory.Alloc((nuint)(width * height * 4));

        return img;
    }

    public void Dispose()
    {
        if (PixelData != null)
        {
            NativeMemory.Free(PixelData);
            PixelData = null;
        }
    }

    public void SetPixel(int x, int y, byte r, byte g, byte b, byte a)
    {
        int index = (y * Width + x) * 4;
        PixelData[index] = r;
        PixelData[index + 1] = g;
        PixelData[index + 2] = b;
        PixelData[index + 3] = a;
    }
}

// 사용 예
unsafe void UseNativeImage()
{
    NativeImage img = NativeImage.Create(1920, 1080);
    try
    {
        img.SetPixel(100, 100, 255, 0, 0, 255);  // 빨간 픽셀

        // 픽셀 데이터 직접 조작
        byte* ptr = img.PixelData;
        for (int i = 0; i < img.Width * img.Height * 4; i++)
        {
            ptr[i] = (byte)(ptr[i] * 0.8);  // 어둡게
        }
    }
    finally
    {
        img.Dispose();  // 메모리 해제 필수!
    }
}
```

## 3.4 Span<T>와 Memory<T> - 현대적 접근

### 3.4.1 Span<T>의 강력함

```csharp
// Span<T>은 스택, 힙, 네이티브 메모리를 모두 표현 가능
void SpanVersatility()
{
    // 1. 스택 메모리
    Span<int> stackSpan = stackalloc int[100];

    // 2. 힙 메모리 (배열)
    int[] heapArray = new int[100];
    Span<int> heapSpan = heapArray;

    // 3. 네이티브 메모리
    unsafe
    {
        int* nativePtr = (int*)NativeMemory.Alloc(100 * sizeof(int));
        Span<int> nativeSpan = new Span<int>(nativePtr, 100);

        // 모두 동일한 API로 사용!
        FillSpan(stackSpan);
        FillSpan(heapSpan);
        FillSpan(nativeSpan);

        NativeMemory.Free(nativePtr);
    }
}

void FillSpan(Span<int> span)
{
    for (int i = 0; i < span.Length; i++)
    {
        span[i] = i * 2;
    }
}
```

### 3.4.2 제로카피 슬라이싱

```csharp
void ZeroCopySlicing()
{
    byte[] data = new byte[1000];

    // ❌ 비효율적: 새 배열 생성
    byte[] copy = data[100..200];  // 복사 발생

    // ✅ 효율적: 참조만 생성
    Span<byte> slice = data.AsSpan()[100..200];  // 복사 없음!

    // slice를 수정하면 원본 data도 변경됨
    slice[0] = 255;
    Console.WriteLine(data[100]);  // 255
}
```

### 3.4.3 C++ 라이브러리와 직접 메모리 공유

```csharp
unsafe class DirectMemorySharing
{
    // C++ DLL 함수
    [DllImport("ImageLib.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void ProcessImage(byte* pixels, int width, int height);

    // ✅ 안전한 래퍼
    public void ProcessImageSafe(Span<byte> pixels, int width, int height)
    {
        if (pixels.Length < width * height * 4)
            throw new ArgumentException("Buffer too small");

        // Span을 고정하여 네이티브 코드에 전달
        fixed (byte* ptr = pixels)
        {
            ProcessImage(ptr, width, height);
        }
    }

    // 사용 예
    public void Example()
    {
        // 관리되는 메모리
        byte[] imageData = new byte[1920 * 1080 * 4];

        // C++ 함수에 안전하게 전달
        ProcessImageSafe(imageData, 1920, 1080);

        // 또는 stackalloc 사용
        Span<byte> smallImage = stackalloc byte[100 * 100 * 4];
        ProcessImageSafe(smallImage, 100, 100);
    }
}
```

## 3.5 고성능 패턴

### 3.5.1 SIMD 벡터화 (System.Runtime.Intrinsics)

```csharp
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

unsafe class SIMDExample
{
    // ❌ 스칼라 코드 (느림)
    public void MultiplyScalar(float[] a, float[] b, float[] result)
    {
        for (int i = 0; i < a.Length; i++)
        {
            result[i] = a[i] * b[i];
        }
    }

    // ✅ SIMD 벡터화 (빠름 - 8배)
    public void MultiplyVectorized(float[] a, float[] b, float[] result)
    {
        if (!Avx.IsSupported)
        {
            MultiplyScalar(a, b, result);
            return;
        }

        int vectorSize = Vector256<float>.Count;  // 8 floats
        int i = 0;

        fixed (float* pA = a, pB = b, pResult = result)
        {
            // 벡터화된 루프
            for (; i <= a.Length - vectorSize; i += vectorSize)
            {
                Vector256<float> va = Avx.LoadVector256(pA + i);
                Vector256<float> vb = Avx.LoadVector256(pB + i);
                Vector256<float> vr = Avx.Multiply(va, vb);
                Avx.Store(pResult + i, vr);
            }
        }

        // 남은 요소 처리
        for (; i < a.Length; i++)
        {
            result[i] = a[i] * b[i];
        }
    }

    // 벤치마크 비교
    public void Benchmark()
    {
        const int size = 1_000_000;
        float[] a = new float[size];
        float[] b = new float[size];
        float[] result = new float[size];

        Array.Fill(a, 2.0f);
        Array.Fill(b, 3.0f);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        MultiplyScalar(a, b, result);
        sw.Stop();
        Console.WriteLine($"Scalar: {sw.ElapsedMilliseconds}ms");

        sw.Restart();
        MultiplyVectorized(a, b, result);
        sw.Stop();
        Console.WriteLine($"SIMD: {sw.ElapsedMilliseconds}ms");
    }
}
```

### 3.5.2 메모리 정렬 최적화

```csharp
unsafe class AlignedMemory
{
    // 정렬되지 않은 메모리 (느림)
    public void UnalignedAccess()
    {
        byte* ptr = (byte*)NativeMemory.Alloc(100);
        try
        {
            // ptr이 16바이트 정렬이 아닐 수 있음
            Vector128<float>* vec = (Vector128<float>*)ptr;
            // 정렬되지 않은 접근 → 성능 저하
        }
        finally
        {
            NativeMemory.Free(ptr);
        }
    }

    // 정렬된 메모리 (빠름)
    public void AlignedAccess()
    {
        const nuint alignment = 16;  // SSE 정렬
        byte* ptr = (byte*)NativeMemory.AlignedAlloc(100, alignment);
        try
        {
            // ptr이 16바이트 정렬 보장
            Vector128<float>* vec = (Vector128<float>*)ptr;
            // 정렬된 접근 → 최고 성능
        }
        finally
        {
            NativeMemory.AlignedFree(ptr);
        }
    }
}
```

### 3.5.3 커스텀 메모리 풀

```csharp
unsafe class MemoryPool
{
    private const int PoolSize = 1024 * 1024;  // 1MB
    private byte* poolStart;
    private byte* current;
    private byte* poolEnd;

    public MemoryPool()
    {
        poolStart = (byte*)NativeMemory.Alloc(PoolSize);
        current = poolStart;
        poolEnd = poolStart + PoolSize;
    }

    public Span<byte> Allocate(int size)
    {
        if (current + size > poolEnd)
            throw new OutOfMemoryException("Pool exhausted");

        byte* ptr = current;
        current += size;
        return new Span<byte>(ptr, size);
    }

    public void Reset()
    {
        current = poolStart;  // 풀 재사용
    }

    public void Dispose()
    {
        if (poolStart != null)
        {
            NativeMemory.Free(poolStart);
            poolStart = null;
        }
    }

    // 사용 예
    public void Example()
    {
        using var pool = new MemoryPool();

        // 빠른 할당 (GC 없음)
        Span<byte> buffer1 = pool.Allocate(1024);
        Span<byte> buffer2 = pool.Allocate(2048);

        // 작업 수행...

        pool.Reset();  // 풀 재사용
    }
}
```

## 3.6 실전: C++ OpenCV와 직접 연동

### C++ OpenCV 함수
```cpp
// OpenCVWrapper.cpp
extern "C" {
    __declspec(dllexport)
    void ApplyGaussianBlur(unsigned char* imageData,
                          int width,
                          int height,
                          int channels,
                          double sigma)
    {
        cv::Mat image(height, width, CV_8UC(channels), imageData);
        cv::GaussianBlur(image, image, cv::Size(0, 0), sigma);
        // imageData가 직접 수정됨!
    }
}
```

### C# Unsafe 래퍼
```csharp
using System;
using System.Runtime.InteropServices;

unsafe class OpenCVInterop
{
    [DllImport("OpenCVWrapper.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void ApplyGaussianBlur(
        byte* imageData,
        int width,
        int height,
        int channels,
        double sigma);

    // ✅ 안전한 고수준 API
    public static void ApplyGaussianBlur(Span<byte> imageData,
                                        int width,
                                        int height,
                                        int channels,
                                        double sigma)
    {
        int expectedSize = width * height * channels;
        if (imageData.Length < expectedSize)
            throw new ArgumentException("Buffer too small");

        fixed (byte* ptr = imageData)
        {
            ApplyGaussianBlur(ptr, width, height, channels, sigma);
        }
    }

    // 실제 사용
    public static void ProcessImage()
    {
        const int width = 1920;
        const int height = 1080;
        const int channels = 3; // BGR

        // 이미지 데이터 (관리되는 메모리)
        byte[] imageData = new byte[width * height * channels];

        // 이미지 로드 (예: File.ReadAllBytes)
        // ...

        // OpenCV 블러 적용
        ApplyGaussianBlur(imageData, width, height, channels, 2.5);

        // 결과가 imageData에 직접 기록됨 (복사 없음!)
    }
}
```

## 3.7 안전성 가이드라인

### 3.7.1 Unsafe 코드 체크리스트

```csharp
unsafe class SafetyChecklist
{
    // ✅ 좋은 예: 경계 검사
    public void SafeAccess(byte* ptr, int length, int index)
    {
        if (index < 0 || index >= length)
            throw new IndexOutOfRangeException();

        ptr[index] = 255;
    }

    // ✅ 좋은 예: null 검사
    public void SafePointer(byte* ptr)
    {
        if (ptr == null)
            throw new ArgumentNullException(nameof(ptr));

        *ptr = 100;
    }

    // ✅ 좋은 예: 메모리 해제 보장
    public void SafeAllocation()
    {
        byte* ptr = null;
        try
        {
            ptr = (byte*)NativeMemory.Alloc(1024);
            // 작업 수행
        }
        finally
        {
            if (ptr != null)
                NativeMemory.Free(ptr);
        }
    }

    // ❌ 나쁜 예: Dangling pointer
    public byte* DanglingPointer()
    {
        Span<byte> stack = stackalloc byte[100];
        fixed (byte* ptr = stack)
        {
            return ptr;  // 위험! 스택 메모리 참조 반환
        }
    }

    // ✅ 좋은 예: Span 반환
    public Span<byte> SafeReturn()
    {
        byte[] heap = new byte[100];
        return heap;  // 안전! 힙 메모리
    }
}
```

### 3.7.2 Unsafe와 Safe 코드 분리

```csharp
// Internal unsafe 구현
internal static class UnsafeHelper
{
    internal static unsafe void FastCopy(byte* src, byte* dest, int length)
    {
        // 고성능 unsafe 코드
        Buffer.MemoryCopy(src, dest, length, length);
    }
}

// Public safe API
public static class ImageUtils
{
    public static void CopyImage(Span<byte> source, Span<byte> destination)
    {
        if (source.Length != destination.Length)
            throw new ArgumentException("Buffers must be same size");

        unsafe
        {
            fixed (byte* pSrc = source, pDest = destination)
            {
                UnsafeHelper.FastCopy(pSrc, pDest, source.Length);
            }
        }
    }
}
```

## 3.8 성능 비교

### 벤치마크: 배열 복사
```csharp
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

[MemoryDiagnoser]
public class ArrayCopyBenchmark
{
    private byte[] source;
    private byte[] destination;

    [GlobalSetup]
    public void Setup()
    {
        source = new byte[1_000_000];
        destination = new byte[1_000_000];
        Random.Shared.NextBytes(source);
    }

    [Benchmark(Baseline = true)]
    public void SafeCopy()
    {
        Array.Copy(source, destination, source.Length);
    }

    [Benchmark]
    public void SpanCopy()
    {
        source.AsSpan().CopyTo(destination);
    }

    [Benchmark]
    public unsafe void UnsafeCopy()
    {
        fixed (byte* pSrc = source, pDest = destination)
        {
            Buffer.MemoryCopy(pSrc, pDest, source.Length, source.Length);
        }
    }
}

// 결과 (예상):
// | Method     | Mean     | Allocated |
// |----------- |---------:|----------:|
// | SafeCopy   | 125.0 μs |       0 B |
// | SpanCopy   | 120.0 μs |       0 B |
// | UnsafeCopy | 118.0 μs |       0 B |
```

## 3.9 언제 Unsafe를 사용할까?

### ✅ Unsafe 사용이 적절한 경우
- C++ 라이브러리와 직접 메모리 공유
- SIMD 벡터화로 극한의 성능 필요
- 대용량 이미지/비디오 처리
- 실시간 스트리밍 (낮은 지연 시간)
- 커스텀 메모리 관리 (풀링, 아레나)

### ❌ Unsafe가 불필요한 경우
- 일반적인 비즈니스 로직
- 작은 데이터셋 (<1MB)
- 성능이 중요하지 않은 코드
- 유지보수성이 더 중요한 경우

### 💡 대안 고려
```csharp
// Unsafe 대신 Span<T> 사용 고려
void SafeAlternative(Span<byte> data)
{
    // 안전하면서도 빠름
    for (int i = 0; i < data.Length; i++)
    {
        data[i] *= 2;
    }
}

// Unsafe가 정말 필요할 때만
unsafe void UnsafeWhenNecessary(byte* data, int length)
{
    // 네이티브 코드와 상호작용 등
    NativeLibrary.ProcessData(data, length);
}
```

---

**다음 장 예고**: 4장에서는 네트워크 스트림 통신에서 C#과 C++를 함께 사용할 때의 최적화 전략을 다룹니다.
