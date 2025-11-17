# 5장. OpenCV 연동 실전 가이드

OpenCV는 C++로 작성된 세계 최고의 컴퓨터 비전 라이브러리입니다. C# 프로젝트에서 OpenCV를 사용하는 세 가지 방법과 성능 비교, 실전 파이프라인 구축을 다룹니다.

## 5.1 OpenCV 연동 방법 비교

| 방법 | 성능 | 유지보수 | 기능 완전성 | 학습 곡선 |
|------|------|---------|-----------|----------|
| **OpenCvSharp** | 95% | ⭐⭐⭐⭐⭐ | 95% | 낮음 |
| **EmguCV** | 90% | ⭐⭐⭐ | 90% | 중간 |
| **직접 P/Invoke** | 100% | ⭐ | 100% | 높음 |

### 5.1.1 OpenCvSharp (권장)

**장점**:
- ✅ 최신 OpenCV 지원 (4.x)
- ✅ 활발한 커뮤니티
- ✅ .NET Core/.NET 6+ 지원
- ✅ NuGet 패키지 관리
- ✅ 네이티브에 가까운 성능

**단점**:
- ⚠️ 일부 최신 기능은 지연 반영

### 5.1.2 EmguCV

**장점**:
- ✅ 오래된 라이브러리 (성숙함)
- ✅ 상업적 지원 (유료)

**단점**:
- ❌ 라이선스 비용 (상업용)
- ❌ 업데이트 느림
- ❌ .NET Framework 중심

### 5.1.3 직접 P/Invoke

**장점**:
- ✅ 최고 성능
- ✅ 완벽한 제어
- ✅ 최신 OpenCV 모든 기능 사용

**단점**:
- ❌ 수동 마샬링 필요
- ❌ 유지보수 어려움
- ❌ 많은 보일러플레이트 코드

## 5.2 OpenCV 환경 구축

### 5.2.1 vcpkg로 OpenCV 설치

```bash
# vcpkg 설치 (Windows)
git clone https://github.com/Microsoft/vcpkg.git
cd vcpkg
./bootstrap-vcpkg.bat

# OpenCV 설치 (x64, 릴리스)
./vcpkg install opencv4:x64-windows

# CMake 통합
./vcpkg integrate install

# 설치 확인
./vcpkg list
# opencv4:x64-windows
```

### 5.2.2 OpenCvSharp NuGet 설치

```bash
# .NET 프로젝트에서
dotnet add package OpenCvSharp4
dotnet add package OpenCvSharp4.runtime.win
# 또는 Linux
dotnet add package OpenCvSharp4.runtime.ubuntu.20.04-x64
```

**프로젝트 파일**:
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="OpenCvSharp4" Version="4.9.0.20240103" />
    <PackageReference Include="OpenCvSharp4.runtime.win" Version="4.9.0.20240103" />
  </ItemGroup>
</Project>
```

## 5.3 OpenCvSharp 기초

### 5.3.1 이미지 로드 및 표시

```csharp
using OpenCvSharp;
using System;

public class OpenCvBasics
{
    public void LoadAndDisplay()
    {
        // 이미지 로드
        using Mat image = Cv2.ImRead("sample.jpg", ImreadModes.Color);

        if (image.Empty())
        {
            Console.WriteLine("이미지를 로드할 수 없습니다.");
            return;
        }

        Console.WriteLine($"Image: {image.Width}x{image.Height}, Channels: {image.Channels()}");

        // 윈도우 표시
        Cv2.ImShow("Original", image);
        Cv2.WaitKey(0);
        Cv2.DestroyAllWindows();
    }

    public void CreateImage()
    {
        // 빈 이미지 생성 (640x480, BGR)
        using Mat image = new Mat(480, 640, MatType.CV_8UC3, new Scalar(0, 0, 0));

        // 사각형 그리기
        Cv2.Rectangle(image, new Point(100, 100), new Point(400, 300),
                     new Scalar(0, 255, 0), 2);

        // 텍스트 쓰기
        Cv2.PutText(image, "Hello OpenCV", new Point(150, 250),
                   HersheyFonts.HersheySimplex, 1.0, new Scalar(255, 255, 255), 2);

        Cv2.ImShow("Created", image);
        Cv2.WaitKey(0);
    }
}
```

### 5.3.2 픽셀 접근

```csharp
public class PixelAccess
{
    // ❌ 느린 방법: GetAt/SetAt (매번 경계 검사)
    public void SlowPixelAccess(Mat image)
    {
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Vec3b color = image.At<Vec3b>(y, x);
                color[0] = (byte)(color[0] * 0.8);  // B
                color[1] = (byte)(color[1] * 0.8);  // G
                color[2] = (byte)(color[2] * 0.8);  // R
                image.Set(y, x, color);
            }
        }
    }

    // ✅ 빠른 방법: 직접 포인터 접근
    public unsafe void FastPixelAccess(Mat image)
    {
        byte* ptr = (byte*)image.DataPointer;
        int channels = image.Channels();
        int total = image.Width * image.Height * channels;

        for (int i = 0; i < total; i++)
        {
            ptr[i] = (byte)(ptr[i] * 0.8);
        }
    }

    // ✅ 더 나은 방법: SIMD 벡터화
    public unsafe void SIMDPixelAccess(Mat image)
    {
        byte* ptr = (byte*)image.DataPointer;
        int total = image.Width * image.Height * image.Channels();

        int i = 0;
        int vectorSize = System.Numerics.Vector<byte>.Count;

        // SIMD 처리
        for (; i <= total - vectorSize; i += vectorSize)
        {
            var vector = new System.Numerics.Vector<byte>(ptr + i);
            vector = System.Numerics.Vector.Multiply(vector, (byte)0.8);
            vector.CopyTo(new Span<byte>(ptr + i, vectorSize));
        }

        // 나머지 처리
        for (; i < total; i++)
        {
            ptr[i] = (byte)(ptr[i] * 0.8);
        }
    }

    // 벤치마크
    public void Benchmark()
    {
        using Mat image = new Mat(1920, 1080, MatType.CV_8UC3);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        SlowPixelAccess(image.Clone());
        Console.WriteLine($"Slow: {sw.ElapsedMilliseconds}ms");  // ~500ms

        sw.Restart();
        unsafe { FastPixelAccess(image.Clone()); }
        Console.WriteLine($"Fast: {sw.ElapsedMilliseconds}ms");  // ~5ms

        sw.Restart();
        unsafe { SIMDPixelAccess(image.Clone()); }
        Console.WriteLine($"SIMD: {sw.ElapsedMilliseconds}ms");  // ~2ms
    }
}
```

## 5.4 실전: 이미지 처리 파이프라인

### 5.4.1 가우시안 블러

```csharp
public class ImageFilters
{
    public Mat ApplyGaussianBlur(Mat source, double sigma)
    {
        Mat blurred = new Mat();
        Cv2.GaussianBlur(source, blurred, new Size(0, 0), sigma);
        return blurred;
    }

    // 커스텀 필터 (Convolution)
    public unsafe Mat ApplyCustomFilter(Mat source)
    {
        // 샤프닝 커널
        float[] kernelData = {
             0, -1,  0,
            -1,  5, -1,
             0, -1,  0
        };

        using Mat kernel = new Mat(3, 3, MatType.CV_32FC1, kernelData);
        Mat result = new Mat();
        Cv2.Filter2D(source, result, MatType.CV_8UC3, kernel);
        return result;
    }
}
```

### 5.4.2 엣지 검출

```csharp
public class EdgeDetection
{
    public Mat CannyEdgeDetection(Mat source, double threshold1 = 50, double threshold2 = 150)
    {
        Mat gray = new Mat();
        Mat edges = new Mat();

        // 그레이스케일 변환
        Cv2.CvtColor(source, gray, ColorConversionCodes.BGR2GRAY);

        // Canny 엣지 검출
        Cv2.Canny(gray, edges, threshold1, threshold2);

        gray.Dispose();
        return edges;
    }

    public Mat SobelEdgeDetection(Mat source)
    {
        Mat gray = new Mat();
        Mat gradX = new Mat();
        Mat gradY = new Mat();
        Mat absGradX = new Mat();
        Mat absGradY = new Mat();
        Mat result = new Mat();

        Cv2.CvtColor(source, gray, ColorConversionCodes.BGR2GRAY);

        // X 방향 그래디언트
        Cv2.Sobel(gray, gradX, MatType.CV_16S, 1, 0, ksize: 3);
        Cv2.ConvertScaleAbs(gradX, absGradX);

        // Y 방향 그래디언트
        Cv2.Sobel(gray, gradY, MatType.CV_16S, 0, 1, ksize: 3);
        Cv2.ConvertScaleAbs(gradY, absGradY);

        // 결합
        Cv2.AddWeighted(absGradX, 0.5, absGradY, 0.5, 0, result);

        gray.Dispose();
        gradX.Dispose();
        gradY.Dispose();
        absGradX.Dispose();
        absGradY.Dispose();

        return result;
    }
}
```

### 5.4.3 객체 검출 (HOG + SVM)

```csharp
public class ObjectDetection
{
    private readonly HOGDescriptor _hog;

    public ObjectDetection()
    {
        _hog = new HOGDescriptor();
        _hog.SetSVMDetector(HOGDescriptor.GetDefaultPeopleDetector());
    }

    public Rect[] DetectPeople(Mat image)
    {
        Rect[] detections = _hog.DetectMultiScale(image);

        // 결과 시각화
        foreach (var rect in detections)
        {
            Cv2.Rectangle(image, rect, new Scalar(0, 255, 0), 2);
        }

        return detections;
    }

    public void Dispose()
    {
        _hog?.Dispose();
    }
}
```

## 5.5 실시간 비디오 처리

### 5.5.1 웹캠 캡처

```csharp
public class VideoCapture
{
    public void ProcessWebcam()
    {
        using var capture = new OpenCvSharp.VideoCapture(0);  // 0 = 기본 카메라

        if (!capture.IsOpened())
        {
            Console.WriteLine("카메라를 열 수 없습니다.");
            return;
        }

        // 해상도 설정
        capture.Set(VideoCaptureProperties.FrameWidth, 1280);
        capture.Set(VideoCaptureProperties.FrameHeight, 720);
        capture.Set(VideoCaptureProperties.Fps, 30);

        using Mat frame = new Mat();
        using var window = new Window("Webcam");

        while (true)
        {
            capture.Read(frame);

            if (frame.Empty())
                break;

            // 프레임 처리
            ProcessFrame(frame);

            // 표시
            window.ShowImage(frame);

            // ESC 키로 종료
            if (Cv2.WaitKey(1) == 27)
                break;
        }
    }

    private void ProcessFrame(Mat frame)
    {
        // 실시간 처리 (가벼워야 함!)
        Cv2.GaussianBlur(frame, frame, new Size(5, 5), 0);
    }
}
```

### 5.5.2 고성능 비디오 파이프라인

```csharp
using System.Threading.Channels;
using System.Threading.Tasks;

public class HighPerformanceVideoPipeline
{
    private readonly Channel<Mat> _frameChannel;
    private readonly ArrayPool<byte> _bufferPool = ArrayPool<byte>.Shared;

    public HighPerformanceVideoPipeline(int bufferSize = 10)
    {
        _frameChannel = Channel.CreateBounded<Mat>(bufferSize);
    }

    public async Task ProcessVideoAsync(string inputPath, string outputPath, CancellationToken ct)
    {
        // 프로듀서: 비디오 읽기
        var readTask = Task.Run(() => ReadFramesAsync(inputPath, ct), ct);

        // 컨슈머: 프레임 처리
        var processTask = Task.Run(() => ProcessFramesAsync(outputPath, ct), ct);

        await Task.WhenAll(readTask, processTask);
    }

    private async Task ReadFramesAsync(string inputPath, CancellationToken ct)
    {
        using var capture = new OpenCvSharp.VideoCapture(inputPath);

        while (!ct.IsCancellationRequested)
        {
            Mat frame = new Mat();
            if (!capture.Read(frame) || frame.Empty())
            {
                frame.Dispose();
                break;
            }

            // 채널로 전송
            await _frameChannel.Writer.WriteAsync(frame, ct);
        }

        _frameChannel.Writer.Complete();
    }

    private async Task ProcessFramesAsync(string outputPath, CancellationToken ct)
    {
        VideoWriter? writer = null;

        await foreach (Mat frame in _frameChannel.Reader.ReadAllAsync(ct))
        {
            using (frame)
            {
                // 첫 프레임에서 VideoWriter 초기화
                if (writer == null)
                {
                    int fourcc = VideoWriter.FourCC('m', 'p', '4', 'v');
                    writer = new VideoWriter(outputPath, fourcc, 30,
                                            new Size(frame.Width, frame.Height));
                }

                // ✅ C++ 네이티브 처리 호출 가능
                ProcessFrameNative(frame);

                // 결과 저장
                writer.Write(frame);
            }
        }

        writer?.Dispose();
    }

    [DllImport("VideoProcessor.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern unsafe void ProcessFrameNative(IntPtr matPtr);

    private unsafe void ProcessFrameNative(Mat frame)
    {
        ProcessFrameNative(frame.CvPtr);
    }
}
```

## 5.6 C++ OpenCV와 직접 연동

### 5.6.1 네이티브 C++ DLL

```cpp
// OpenCVWrapper.cpp
#include <opencv2/opencv.hpp>

extern "C" {
    __declspec(dllexport)
    void* CreateMat(int rows, int cols, int type)
    {
        return new cv::Mat(rows, cols, type);
    }

    __declspec(dllexport)
    void DeleteMat(void* mat)
    {
        delete static_cast<cv::Mat*>(mat);
    }

    __declspec(dllexport)
    unsigned char* GetMatData(void* mat)
    {
        return static_cast<cv::Mat*>(mat)->data;
    }

    __declspec(dllexport)
    void GaussianBlurNative(void* src, void* dst, int ksize, double sigma)
    {
        cv::Mat* srcMat = static_cast<cv::Mat*>(src);
        cv::Mat* dstMat = static_cast<cv::Mat*>(dst);

        cv::GaussianBlur(*srcMat, *dstMat, cv::Size(ksize, ksize), sigma);
    }

    // 고성능 커스텀 필터
    __declspec(dllexport)
    void CustomFilter(unsigned char* data, int width, int height, int channels)
    {
        cv::Mat mat(height, width, CV_8UC(channels), data);

        // SIMD 최적화된 OpenCV 함수 사용
        cv::Mat kernel = (cv::Mat_<float>(3, 3) <<
            0, -1, 0,
            -1, 5, -1,
            0, -1, 0);

        cv::filter2D(mat, mat, -1, kernel);
        // data가 직접 수정됨!
    }

    // 멀티스레드 배치 처리
    __declspec(dllexport)
    void BatchProcessImages(unsigned char** images, int count,
                           int width, int height, int channels)
    {
        #pragma omp parallel for
        for (int i = 0; i < count; ++i)
        {
            cv::Mat mat(height, width, CV_8UC(channels), images[i]);
            cv::GaussianBlur(mat, mat, cv::Size(5, 5), 1.5);
        }
    }
}
```

### 5.6.2 C# P/Invoke 래퍼

```csharp
using System;
using System.Runtime.InteropServices;

public unsafe class OpenCVNative
{
    private const string DllName = "OpenCVWrapper.dll";

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr CreateMat(int rows, int cols, int type);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void DeleteMat(IntPtr mat);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern byte* GetMatData(IntPtr mat);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void GaussianBlurNative(IntPtr src, IntPtr dst, int ksize, double sigma);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void CustomFilter(byte* data, int width, int height, int channels);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void BatchProcessImages(byte** images, int count,
                                                int width, int height, int channels);

    // 고수준 래퍼
    public class NativeMat : IDisposable
    {
        private IntPtr _handle;

        public NativeMat(int rows, int cols, int type)
        {
            _handle = CreateMat(rows, cols, type);
        }

        public byte* Data => GetMatData(_handle);

        public void ApplyGaussianBlur(NativeMat dst, int ksize, double sigma)
        {
            GaussianBlurNative(_handle, dst._handle, ksize, sigma);
        }

        public void Dispose()
        {
            if (_handle != IntPtr.Zero)
            {
                DeleteMat(_handle);
                _handle = IntPtr.Zero;
            }
        }
    }
}

// 사용 예
public class Usage
{
    public unsafe void UseNativeOpenCV()
    {
        using var src = new OpenCVNative.NativeMat(480, 640, 16);  // CV_8UC3
        using var dst = new OpenCVNative.NativeMat(480, 640, 16);

        // 고성능 네이티브 처리
        src.ApplyGaussianBlur(dst, 5, 1.5);

        // 또는 직접 포인터 접근
        byte[] imageData = new byte[640 * 480 * 3];
        fixed (byte* ptr = imageData)
        {
            OpenCVNative.CustomFilter(ptr, 640, 480, 3);
        }
    }
}
```

## 5.7 성능 프로파일링

### 5.7.1 OpenCV 함수 벤치마크

```csharp
using BenchmarkDotNet.Attributes;

[MemoryDiagnoser]
public class OpenCVBenchmark
{
    private Mat _image;

    [GlobalSetup]
    public void Setup()
    {
        _image = new Mat(1920, 1080, MatType.CV_8UC3);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _image?.Dispose();
    }

    [Benchmark(Baseline = true)]
    public void GaussianBlurOpenCvSharp()
    {
        using var result = new Mat();
        Cv2.GaussianBlur(_image, result, new Size(5, 5), 1.5);
    }

    [Benchmark]
    public unsafe void GaussianBlurNative()
    {
        byte* data = (byte*)_image.DataPointer;
        OpenCVNative.CustomFilter(data, _image.Width, _image.Height, _image.Channels());
    }

    [Benchmark]
    public void MedianBlur()
    {
        using var result = new Mat();
        Cv2.MedianBlur(_image, result, 5);
    }

    [Benchmark]
    public void BilateralFilter()
    {
        using var result = new Mat();
        Cv2.BilateralFilter(_image, result, 9, 75, 75);
    }
}

// 예상 결과:
// | Method                  | Mean      | Allocated |
// |------------------------ |----------:|----------:|
// | GaussianBlurOpenCvSharp |   5.2 ms  |     256 B |
// | GaussianBlurNative      |   4.8 ms  |       0 B |
// | MedianBlur              |  45.0 ms  |     256 B |
// | BilateralFilter         | 120.0 ms  |     256 B |
```

## 5.8 실전 팁

### 5.8.1 메모리 관리

```csharp
public class MemoryBestPractices
{
    // ❌ 나쁜 예: 메모리 누수
    public void LeakyCode()
    {
        for (int i = 0; i < 1000; i++)
        {
            Mat image = Cv2.ImRead("test.jpg");
            // Dispose 호출 안함!
        }
    }

    // ✅ 좋은 예: using 사용
    public void GoodCode()
    {
        for (int i = 0; i < 1000; i++)
        {
            using Mat image = Cv2.ImRead("test.jpg");
            // 자동으로 네이티브 메모리 해제
        }
    }

    // ✅ 더 나은 예: 재사용
    public void BestCode()
    {
        using Mat image = new Mat();

        for (int i = 0; i < 1000; i++)
        {
            Cv2.ImRead("test.jpg", image, ImreadModes.Color);
            // image 객체 재사용
        }
    }
}
```

### 5.8.2 병렬 처리

```csharp
public class ParallelProcessing
{
    public void ProcessImagesParallel(string[] imagePaths)
    {
        // OpenCV는 내부적으로 멀티스레드 사용
        // 추가 병렬화 시 주의!

        Parallel.ForEach(imagePaths, new ParallelOptions { MaxDegreeOfParallelism = 4 },
            path =>
            {
                using Mat image = Cv2.ImRead(path);
                using Mat result = new Mat();

                Cv2.GaussianBlur(image, result, new Size(5, 5), 1.5);
                Cv2.ImWrite($"processed_{Path.GetFileName(path)}", result);
            });
    }
}
```

### 5.8.3 GPU 가속 (CUDA)

```csharp
// OpenCV CUDA 모듈 사용 (cuda 패키지 필요)
public class GPUProcessing
{
    public void UseGPU()
    {
        // CPU Mat
        using Mat cpuImage = Cv2.ImRead("test.jpg");

        // GPU 업로드
        using var gpuImage = new GpuMat();
        gpuImage.Upload(cpuImage);

        // GPU 처리
        using var gpuResult = new GpuMat();
        // Cv2.Cuda.GaussianBlur(gpuImage, gpuResult, new Size(5, 5), 1.5);

        // CPU 다운로드
        using Mat result = new Mat();
        gpuResult.Download(result);

        Cv2.ImWrite("output.jpg", result);
    }
}
```

---

**다음 장 예고**: 6장에서는 C++과 C#의 메모리 관리 차이, RAII vs IDisposable, 메모리 누수 탐지 방법을 심도 있게 다룹니다.
