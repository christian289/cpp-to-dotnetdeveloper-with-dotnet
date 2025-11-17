# 2장. C++ DLL 인터롭 마스터하기

C# 애플리케이션에서 C++ 네이티브 라이브러리를 사용하는 것은 성능이 중요한 작업(이미지 처리, 과학 계산, 게임 엔진 등)에서 필수적입니다. 이 장에서는 세 가지 주요 방법을 깊이 있게 다룹니다.

## 2.1 인터롭 방법 비교

| 방법 | 성능 | 복잡도 | 사용 사례 | C++ 코드 수정 |
|------|------|--------|----------|--------------|
| **P/Invoke** | 높음 | 중간 | C 스타일 API | 최소 (extern "C") |
| **C++/CLI** | 중간 | 낮음 | C++ 클래스 래핑 | 브릿지 코드 필요 |
| **COM Interop** | 중간 | 높음 | 레거시 시스템 | COM 인터페이스 구현 |
| **NativeAOT** | 매우 높음 | 낮음 | .NET 7+ 양방향 호출 | 최소 |

## 2.2 P/Invoke (Platform Invoke) 심화

### 2.2.1 선수 지식

P/Invoke를 제대로 사용하려면 다음을 이해해야 합니다:

1. **호출 규약 (Calling Convention)**
   - `__cdecl`: C 기본 (호출자가 스택 정리)
   - `__stdcall`: Windows API 기본 (피호출자가 스택 정리)
   - `__fastcall`: 레지스터를 통한 인수 전달

2. **이름 맹글링 (Name Mangling)**
   - C++는 함수 오버로딩을 위해 이름을 변환
   - `extern "C"`로 C 스타일 이름 유지

3. **ABI (Application Binary Interface)**
   - x86 vs x64 차이
   - 구조체 정렬, 패딩

4. **마샬링 (Marshaling)**
   - .NET 타입 ↔ C++ 타입 변환
   - 메모리 레이아웃 일치

### 2.2.2 기본 P/Invoke 예제

**C++ 네이티브 DLL (MathLib.cpp)**:
```cpp
// MathLib.h
#pragma once

#ifdef MATHLIB_EXPORTS
#define MATHLIB_API __declspec(dllexport)
#else
#define MATHLIB_API __declspec(dllimport)
#endif

extern "C" {
    // 간단한 함수
    MATHLIB_API int Add(int a, int b);

    // 포인터 사용
    MATHLIB_API void ProcessArray(int* data, int length);

    // 문자열 처리
    MATHLIB_API const char* GetVersion();

    // 구조체 전달
    typedef struct {
        double x;
        double y;
        double z;
    } Vector3;

    MATHLIB_API double DotProduct(Vector3 a, Vector3 b);

    // 콜백 함수
    typedef void (*ProgressCallback)(int percent);
    MATHLIB_API void LongOperation(ProgressCallback callback);
}

// MathLib.cpp
#include "MathLib.h"
#include <cstring>

extern "C" {
    MATHLIB_API int Add(int a, int b) {
        return a + b;
    }

    MATHLIB_API void ProcessArray(int* data, int length) {
        for (int i = 0; i < length; ++i) {
            data[i] *= 2;
        }
    }

    MATHLIB_API const char* GetVersion() {
        static const char* version = "1.0.0";
        return version;
    }

    MATHLIB_API double DotProduct(Vector3 a, Vector3 b) {
        return a.x * b.x + a.y * b.y + a.z * b.z;
    }

    MATHLIB_API void LongOperation(ProgressCallback callback) {
        for (int i = 0; i <= 100; i += 10) {
            callback(i);
            // 실제 작업 시뮬레이션
        }
    }
}
```

**C# P/Invoke 선언 (MathLibWrapper.cs)**:
```csharp
using System;
using System.Runtime.InteropServices;

namespace MathLibWrapper
{
    public static class MathLib
    {
        // DLL 경로 지정 (플랫폼별 처리 가능)
        private const string DllName = "MathLib.dll";

        // 기본 함수 호출
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int Add(int a, int b);

        // 배열 전달 (ref로 수정 가능하게)
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void ProcessArray([In, Out] int[] data, int length);

        // 문자열 반환 (메모리 관리 주의!)
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.LPStr)]
        public static extern string GetVersion();

        // 구조체 전달 (값 복사)
        [StructLayout(LayoutKind.Sequential)]
        public struct Vector3
        {
            public double X;
            public double Y;
            public double Z;
        }

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern double DotProduct(Vector3 a, Vector3 b);

        // 콜백 델리게이트
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void ProgressCallback(int percent);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void LongOperation(ProgressCallback callback);
    }

    // 사용 예제
    public class Program
    {
        static void Main()
        {
            // 1. 간단한 호출
            int result = MathLib.Add(5, 3);
            Console.WriteLine($"5 + 3 = {result}");

            // 2. 배열 처리
            int[] numbers = { 1, 2, 3, 4, 5 };
            MathLib.ProcessArray(numbers, numbers.Length);
            Console.WriteLine($"Doubled: {string.Join(", ", numbers)}");

            // 3. 문자열
            string version = MathLib.GetVersion();
            Console.WriteLine($"Version: {version}");

            // 4. 구조체
            var v1 = new MathLib.Vector3 { X = 1, Y = 2, Z = 3 };
            var v2 = new MathLib.Vector3 { X = 4, Y = 5, Z = 6 };
            double dot = MathLib.DotProduct(v1, v2);
            Console.WriteLine($"Dot product: {dot}");

            // 5. 콜백
            MathLib.LongOperation(percent =>
            {
                Console.WriteLine($"Progress: {percent}%");
            });
        }
    }
}
```

### 2.2.3 고급 마샬링 시나리오

#### 복잡한 구조체 마샬링

```cpp
// C++ 측
struct ComplexData {
    int id;
    char name[256];
    double* values;  // 동적 배열
    int valueCount;
};

extern "C" MATHLIB_API void ProcessComplexData(ComplexData* data);
```

```csharp
// C# 측
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
public struct ComplexData
{
    public int Id;

    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
    public string Name;

    public IntPtr Values;  // double* → IntPtr
    public int ValueCount;
}

[DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
public static extern void ProcessComplexData(ref ComplexData data);

// 사용 예제
public void UseComplexData()
{
    var data = new ComplexData
    {
        Id = 1,
        Name = "TestData",
        ValueCount = 5
    };

    // 동적 배열 할당
    data.Values = Marshal.AllocHGlobal(sizeof(double) * data.ValueCount);
    try
    {
        // double 배열 복사
        double[] values = { 1.0, 2.0, 3.0, 4.0, 5.0 };
        Marshal.Copy(values, 0, data.Values, values.Length);

        // 네이티브 함수 호출
        ProcessComplexData(ref data);

        // 결과 읽기
        double[] result = new double[data.ValueCount];
        Marshal.Copy(data.Values, result, 0, data.ValueCount);
    }
    finally
    {
        // 메모리 해제 (중요!)
        Marshal.FreeHGlobal(data.Values);
    }
}
```

#### 문자열 마샬링의 함정

```csharp
// ❌ 잘못된 예: 메모리 누수 가능
[DllImport(DllName)]
[return: MarshalAs(UnmanagedType.LPStr)]
public static extern string GetAllocatedString();  // 누가 메모리를 해제?

// ✅ 올바른 예 1: 고정 크기 버퍼
[DllImport(DllName)]
public static extern void GetString(
    [MarshalAs(UnmanagedType.LPStr)] StringBuilder buffer,
    int bufferSize);

public string GetStringSafe()
{
    var buffer = new StringBuilder(256);
    GetString(buffer, buffer.Capacity);
    return buffer.ToString();
}

// ✅ 올바른 예 2: 네이티브 측에서 해제 함수 제공
[DllImport(DllName)]
public static extern IntPtr GetAllocatedString();

[DllImport(DllName)]
public static extern void FreeString(IntPtr str);

public string GetStringWithCleanup()
{
    IntPtr ptr = GetAllocatedString();
    try
    {
        return Marshal.PtrToStringAnsi(ptr) ?? string.Empty;
    }
    finally
    {
        FreeString(ptr);
    }
}
```

### 2.2.4 성능 최적화 팁

#### 1. 마샬링 비용 최소화

```csharp
// ❌ 비효율적: 매 호출마다 마샬링
for (int i = 0; i < 1000000; i++)
{
    int result = MathLib.Add(i, i + 1);  // 크로스 경계 오버헤드
}

// ✅ 효율적: 배치 처리
int[] inputs = new int[1000000];
int[] results = new int[1000000];
for (int i = 0; i < inputs.Length; i++)
{
    inputs[i] = i;
}
MathLib.AddBatch(inputs, results, inputs.Length);  // 단일 호출
```

#### 2. Blittable 타입 사용

```csharp
// Blittable 타입 (마샬링 불필요, 메모리 레이아웃이 동일)
// int, float, double, byte, IntPtr, structs of blittable types

// ✅ Blittable - 빠름
[StructLayout(LayoutKind.Sequential)]
public struct BlittablePoint
{
    public double X;
    public double Y;
}

// ❌ Non-Blittable - 느림
[StructLayout(LayoutKind.Sequential)]
public struct NonBlittableData
{
    public bool Flag;      // bool → 4 bytes 변환
    public string Name;    // 문자열 마샬링
}
```

#### 3. SetLastError 최적화

```csharp
// ❌ 항상 SetLastError=true는 성능 저하
[DllImport(DllName, SetLastError = true)]
public static extern int Function1();

// ✅ 필요할 때만 사용
[DllImport(DllName, SetLastError = false)]  // 기본값
public static extern int Function2();

// SetLastError가 필요한 경우만 true
[DllImport(DllName, SetLastError = true)]
public static extern int FunctionThatMightFail();

public void UseFunctionSafely()
{
    int result = FunctionThatMightFail();
    if (result == -1)
    {
        int error = Marshal.GetLastWin32Error();
        throw new Win32Exception(error);
    }
}
```

## 2.3 C++/CLI: 강력한 브릿지 레이어

### 2.3.1 C++/CLI란?

C++/CLI는 .NET과 네이티브 C++ 사이의 양방향 브릿지입니다.

**장점**:
- ✅ C++ 클래스를 직접 래핑 가능
- ✅ C++ 예외를 .NET 예외로 자동 변환
- ✅ C++ 템플릿, STL 사용 가능
- ✅ 복잡한 마샬링 로직 숨김

**단점**:
- ❌ Windows 전용 (Visual Studio)
- ❌ 약간의 성능 오버헤드
- ❌ 추가 DLL 필요

### 2.3.2 C++/CLI 프로젝트 생성

**Visual Studio 설정**:
1. 새 프로젝트 → "CLR 클래스 라이브러리"
2. 프로젝트 속성:
   - 공용 언어 런타임 지원: `/clr`
   - .NET 버전: .NET 6.0 이상

### 2.3.3 네이티브 C++ 클래스 래핑

**네이티브 C++ 클래스 (ImageProcessor.h/cpp)**:
```cpp
// ImageProcessor.h (네이티브 C++)
#pragma once
#include <vector>
#include <string>

class ImageProcessor
{
public:
    ImageProcessor(int width, int height);
    ~ImageProcessor();

    void ApplyGaussianBlur(double sigma);
    void Resize(int newWidth, int newHeight);
    std::vector<unsigned char> GetPixelData() const;
    void SaveToFile(const std::string& filename);

private:
    int width_;
    int height_;
    std::vector<unsigned char> pixels_;

    void ValidateDimensions();
};

// ImageProcessor.cpp
#include "ImageProcessor.h"
#include <algorithm>
#include <stdexcept>

ImageProcessor::ImageProcessor(int width, int height)
    : width_(width), height_(height)
{
    ValidateDimensions();
    pixels_.resize(width_ * height_ * 4); // RGBA
}

ImageProcessor::~ImageProcessor() = default;

void ImageProcessor::ApplyGaussianBlur(double sigma)
{
    // 복잡한 블러 알고리즘 구현
    // ...
}

void ImageProcessor::Resize(int newWidth, int newHeight)
{
    // 리사이즈 알고리즘
    width_ = newWidth;
    height_ = newHeight;
    ValidateDimensions();
    pixels_.resize(width_ * height_ * 4);
}

std::vector<unsigned char> ImageProcessor::GetPixelData() const
{
    return pixels_;
}

void ImageProcessor::SaveToFile(const std::string& filename)
{
    // 파일 저장 로직
}

void ImageProcessor::ValidateDimensions()
{
    if (width_ <= 0 || height_ <= 0)
    {
        throw std::invalid_argument("Dimensions must be positive");
    }
}
```

**C++/CLI 래퍼 (ImageProcessorWrapper.h/cpp)**:
```cpp
// ImageProcessorWrapper.h (C++/CLI)
#pragma once

using namespace System;
using namespace System::Collections::Generic;

// 네이티브 C++ 헤더
#include "ImageProcessor.h"

namespace ImageProcessing {

    // .NET에서 사용할 공용 클래스
    public ref class ManagedImageProcessor
    {
    public:
        ManagedImageProcessor(int width, int height);
        ~ManagedImageProcessor();
        !ManagedImageProcessor();  // Finalizer

        void ApplyGaussianBlur(double sigma);
        void Resize(int newWidth, int newHeight);
        array<unsigned char>^ GetPixelData();
        void SaveToFile(String^ filename);

        property int Width {
            int get() { return width_; }
        }

        property int Height {
            int get() { return height_; }
        }

    private:
        // 네이티브 C++ 객체를 포인터로 보관
        ImageProcessor* nativeProcessor_;
        int width_;
        int height_;
    };
}

// ImageProcessorWrapper.cpp
#include "ImageProcessorWrapper.h"
#include <msclr/marshal_cppstd.h>  // C++ std::string ↔ .NET String 변환

using namespace msclr::interop;

namespace ImageProcessing {

    ManagedImageProcessor::ManagedImageProcessor(int width, int height)
        : width_(width), height_(height)
    {
        try
        {
            nativeProcessor_ = new ImageProcessor(width, height);
        }
        catch (const std::exception& ex)
        {
            // C++ 예외 → .NET 예외 변환
            throw gcnew InvalidOperationException(
                gcnew String(ex.what())
            );
        }
    }

    ManagedImageProcessor::~ManagedImageProcessor()
    {
        // Dispose 패턴
        if (nativeProcessor_ != nullptr)
        {
            delete nativeProcessor_;
            nativeProcessor_ = nullptr;
        }
    }

    ManagedImageProcessor::!ManagedImageProcessor()
    {
        // Finalizer - GC가 호출
        this->~ManagedImageProcessor();
    }

    void ManagedImageProcessor::ApplyGaussianBlur(double sigma)
    {
        if (nativeProcessor_ == nullptr)
            throw gcnew ObjectDisposedException("ManagedImageProcessor");

        try
        {
            nativeProcessor_->ApplyGaussianBlur(sigma);
        }
        catch (const std::exception& ex)
        {
            throw gcnew InvalidOperationException(gcnew String(ex.what()));
        }
    }

    void ManagedImageProcessor::Resize(int newWidth, int newHeight)
    {
        if (nativeProcessor_ == nullptr)
            throw gcnew ObjectDisposedException("ManagedImageProcessor");

        nativeProcessor_->Resize(newWidth, newHeight);
        width_ = newWidth;
        height_ = newHeight;
    }

    array<unsigned char>^ ManagedImageProcessor::GetPixelData()
    {
        if (nativeProcessor_ == nullptr)
            throw gcnew ObjectDisposedException("ManagedImageProcessor");

        // std::vector → managed array 변환
        std::vector<unsigned char> nativeData = nativeProcessor_->GetPixelData();
        array<unsigned char>^ managedArray = gcnew array<unsigned char>(nativeData.size());

        // 데이터 복사
        for (size_t i = 0; i < nativeData.size(); ++i)
        {
            managedArray[i] = nativeData[i];
        }

        return managedArray;
    }

    void ManagedImageProcessor::SaveToFile(String^ filename)
    {
        if (nativeProcessor_ == nullptr)
            throw gcnew ObjectDisposedException("ManagedImageProcessor");

        // .NET String → std::string 변환
        std::string nativeFilename = marshal_as<std::string>(filename);

        try
        {
            nativeProcessor_->SaveToFile(nativeFilename);
        }
        catch (const std::exception& ex)
        {
            throw gcnew System::IO::IOException(gcnew String(ex.what()));
        }
    }
}
```

**C# 사용 코드**:
```csharp
using ImageProcessing;
using System;

class Program
{
    static void Main()
    {
        // C++/CLI 래퍼를 통해 네이티브 C++ 사용
        using (var processor = new ManagedImageProcessor(1920, 1080))
        {
            Console.WriteLine($"Image: {processor.Width}x{processor.Height}");

            // 네이티브 C++ 함수 호출
            processor.ApplyGaussianBlur(2.5);
            processor.Resize(1280, 720);

            // 데이터 가져오기
            byte[] pixels = processor.GetPixelData();
            Console.WriteLine($"Pixel data size: {pixels.Length} bytes");

            // 파일 저장
            processor.SaveToFile("output.png");
        }
        // Dispose 자동 호출 → 네이티브 메모리 해제
    }
}
```

### 2.3.4 C++/CLI 고급 기법

#### 1. STL 컨테이너 변환

```cpp
// C++/CLI 헬퍼 클래스
public ref class CollectionConverter
{
public:
    // std::vector<T> → List<T>
    generic<typename T> where T : value class
    static List<T>^ ToList(const std::vector<T>& vec)
    {
        auto list = gcnew List<T>(vec.size());
        for (const auto& item : vec)
        {
            list->Add(item);
        }
        return list;
    }

    // std::map<K,V> → Dictionary<K,V>
    generic<typename K, typename V>
    where K : value class
    where V : value class
    static Dictionary<K,V>^ ToDictionary(const std::map<K,V>& map)
    {
        auto dict = gcnew Dictionary<K,V>();
        for (const auto& [key, value] : map)
        {
            dict[key] = value;
        }
        return dict;
    }
};
```

#### 2. 성능 최적화: 포인터 직접 전달

```cpp
// Zero-copy: 포인터 핀닝
public ref class FastImageProcessor
{
public:
    void ProcessImage(array<unsigned char>^ managedPixels)
    {
        // 관리 배열을 고정하여 GC 이동 방지
        pin_ptr<unsigned char> pinnedPixels = &managedPixels[0];

        // 네이티브 포인터로 직접 접근
        unsigned char* nativePtr = pinnedPixels;
        int length = managedPixels->Length;

        // 네이티브 함수 호출 (복사 없음!)
        NativeProcessImage(nativePtr, length);
    }

private:
    void NativeProcessImage(unsigned char* pixels, int length)
    {
        // 고성능 네이티브 처리
        for (int i = 0; i < length; ++i)
        {
            pixels[i] = static_cast<unsigned char>(pixels[i] * 1.2);
        }
    }
};
```

## 2.4 COM Interop

COM (Component Object Model)은 레거시 시스템 통합에 유용합니다.

### 2.4.1 COM 인터페이스 정의 (C++)

```cpp
// MathComponent.idl
import "oaidl.idl";
import "ocidl.idl";

[
    object,
    uuid(12345678-1234-1234-1234-123456789ABC),
    pointer_default(unique)
]
interface IMathOperations : IUnknown
{
    HRESULT Add([in] int a, [in] int b, [out, retval] int* result);
    HRESULT Multiply([in] int a, [in] int b, [out, retval] int* result);
};

[
    uuid(87654321-4321-4321-4321-CBA987654321),
    version(1.0)
]
library MathComponentLib
{
    [uuid(ABCDEFGH-ABCD-ABCD-ABCD-ABCDEFGHIJKL)]
    coclass MathComponent
    {
        [default] interface IMathOperations;
    };
};
```

### 2.4.2 C#에서 COM 사용

```csharp
// COM 참조 추가 후 (또는 tlbimp.exe 사용)
using MathComponentLib;

class Program
{
    static void Main()
    {
        // COM 객체 생성
        var math = new MathComponent();

        // 메서드 호출
        int result = math.Add(5, 3);
        Console.WriteLine($"5 + 3 = {result}");

        // COM 객체 해제
        System.Runtime.InteropServices.Marshal.ReleaseComObject(math);
    }
}
```

## 2.5 NativeAOT Reverse P/Invoke (.NET 7+)

.NET 7부터는 C# 코드를 네이티브 DLL로 컴파일하여 C++에서 호출할 수 있습니다.

### C# DLL (NativeExports.cs)

```csharp
using System.Runtime.InteropServices;

public class NativeExports
{
    [UnmanagedCallersOnly(EntryPoint = "AddNumbers")]
    public static int Add(int a, int b)
    {
        return a + b;
    }

    [UnmanagedCallersOnly(EntryPoint = "ProcessData")]
    public static unsafe void ProcessData(byte* data, int length)
    {
        for (int i = 0; i < length; i++)
        {
            data[i] = (byte)(data[i] * 2);
        }
    }
}
```

### 프로젝트 파일 (.csproj)

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <PublishAot>true</PublishAot>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
  </PropertyGroup>
</Project>
```

### C++에서 호출

```cpp
// C++ 측
typedef int (*AddFunc)(int, int);
typedef void (*ProcessDataFunc)(unsigned char*, int);

int main()
{
    HMODULE lib = LoadLibraryA("MyCSharpLib.dll");

    auto addFunc = (AddFunc)GetProcAddress(lib, "AddNumbers");
    int result = addFunc(5, 3);  // C# 코드 호출!

    FreeLibrary(lib);
    return 0;
}
```

## 2.6 성능 비교

| 시나리오 | P/Invoke | C++/CLI | COM | NativeAOT |
|---------|----------|---------|-----|-----------|
| 단순 함수 호출 (1M) | 15ms | 20ms | 50ms | 10ms |
| 대용량 배열 전달 (100MB) | 50ms | 45ms | 200ms | 40ms |
| 복잡한 구조체 | 80ms | 60ms | 150ms | 70ms |
| 객체 지향 래핑 | 어려움 | 쉬움 | 중간 | 어려움 |

## 2.7 선택 가이드

```
시작
 │
 ├─ C 스타일 API만 필요? → P/Invoke
 │
 ├─ C++ 클래스 래핑 필요? (Windows만) → C++/CLI
 │
 ├─ 레거시 COM 시스템? → COM Interop
 │
 ├─ C++에서 C# 호출? → NativeAOT
 │
 └─ 크로스 플랫폼 + 고성능? → P/Invoke + C extern "C" 래퍼
```

## 2.8 일반적인 함정과 해결책

### 함정 1: 메모리 누수

```csharp
// ❌ 잘못된 예
[DllImport("lib.dll")]
public static extern IntPtr GetData();

public void LeakyCode()
{
    IntPtr ptr = GetData();
    // 누수! 메모리를 해제하지 않음
}

// ✅ 올바른 예
[DllImport("lib.dll")]
public static extern IntPtr GetData();

[DllImport("lib.dll")]
public static extern void FreeData(IntPtr ptr);

public void SafeCode()
{
    IntPtr ptr = GetData();
    try
    {
        // 데이터 사용
    }
    finally
    {
        FreeData(ptr);
    }
}
```

### 함정 2: 잘못된 구조체 레이아웃

```cpp
// C++ 측
#pragma pack(push, 1)  // 1바이트 정렬
struct PackedData {
    char flag;
    int value;
};
#pragma pack(pop)
```

```csharp
// C# 측 - 정렬 명시 필수!
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct PackedData
{
    public byte Flag;
    public int Value;
}
```

### 함정 3: 문자 인코딩 불일치

```cpp
// C++ - UTF-16 (wchar_t)
extern "C" __declspec(dllexport)
const wchar_t* GetWideString();
```

```csharp
// C# - 올바른 인코딩 지정
[DllImport("lib.dll", CharSet = CharSet.Unicode)]
[return: MarshalAs(UnmanagedType.LPWStr)]
public static extern string GetWideString();
```

---

**다음 장 예고**: 3장에서는 C# unsafe 코드와 포인터를 활용하여 C++ 수준의 성능을 달성하는 방법을 다룹니다.
