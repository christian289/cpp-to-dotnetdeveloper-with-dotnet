# 예제 코드

이 디렉토리는 전자책의 실습 예제 코드를 포함합니다.

## 예제 실행 방법

### 1. P/Invoke 예제

```bash
cd examples/interop
dotnet run
```

**예상 출력**:
```
P/Invoke Examples

=== Basic P/Invoke Demo ===
Hello from C#!
String length (from C): 14

=== Struct Marshal Demo ===
Point 1: (1, 2, 3)
Point 2: (4, 5, 6)
Struct size: 24 bytes

=== String Marshal Demo ===
Computer Name: YOUR-COMPUTER

=== Array Marshal Demo ===
...
```

### 2. Unsafe 코드 예제

```bash
cd examples/unsafe
dotnet run
```

**예상 출력**:
```
Unsafe Code Examples

=== Pointer Basics ===
Value: 42
Pointer address: 0x...
Dereferenced value: 42
Modified value: 100
...
```

### 3. 네트워킹 예제

```bash
cd examples/networking
dotnet run
```

### 4. OpenCV 예제

**사전 요구사항**:
```bash
dotnet add package OpenCvSharp4
dotnet add package OpenCvSharp4.runtime.win
```

**실행**:
```bash
cd examples/opencv
dotnet run
```

### 5. 성능 예제

```bash
cd examples/performance
dotnet run
```

## C++ 네이티브 DLL 빌드

일부 예제는 C++ DLL이 필요합니다:

```bash
# Windows (Visual Studio)
cd native
mkdir build && cd build
cmake ..
cmake --build . --config Release

# Linux
cd native
mkdir build && cd build
cmake -DCMAKE_BUILD_TYPE=Release ..
make
```

## 요구사항

- .NET 8.0 SDK 이상
- (선택) Visual Studio 2022 (C++ 워크로드)
- (선택) CMake 3.20 이상

## 문제 해결

### DLL을 찾을 수 없음

DLL 파일이 실행 파일과 같은 디렉토리에 있는지 확인하세요:

```bash
# DLL 복사
cp native/build/Release/*.dll examples/interop/bin/Debug/net8.0/
```

### OpenCV 관련 오류

NuGet 패키지가 올바르게 설치되었는지 확인:

```bash
dotnet restore
```

## 추가 학습

각 예제에 대한 자세한 설명은 전자책의 해당 챕터를 참조하세요.
