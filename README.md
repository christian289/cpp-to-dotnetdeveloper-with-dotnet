# .NET 개발자를 위한 C++ 실전 가이드

고급 .NET 개발자가 C++을 활용하여 성능을 극대화하고 네이티브 라이브러리를 효과적으로 통합하기 위한 실전 가이드북입니다.

## 📖 목차

### [1장. C++과 C# 생태계 완전 비교](docs/chapters/01-ecosystem-comparison.md)
- C++ 표준과 버전 (C++98/03/11/14/17/20/23)
- C#과 C++ 개발 환경 전체 비교
- 빌드 시스템, 패키지 매니저, IDE 비교
- 배포 모델과 런타임 차이

### [2장. C++ DLL 인터롭 마스터하기](docs/chapters/02-dll-interop.md)
- P/Invoke 심화: 마샬링 최적화
- C++/CLI: 브릿지 레이어 구축
- COM Interop 활용
- 성능 비교와 선택 기준

### [3장. C# Unsafe 코드와 포인터 활용](docs/chapters/03-unsafe-pointers.md)
- Unsafe 컨텍스트 완전 이해
- 고정 메모리와 GC 상호작용
- Span<T>, Memory<T>를 활용한 제로카피 프로그래밍
- 실전: C++ 라이브러리와 직접 메모리 공유

### [4장. 네트워크 스트림 통신 최적화](docs/chapters/04-network-optimization.md)
- C#과 C++ 간 고성능 데이터 전송
- 직렬화/역직렬화 전략
- 메모리 풀링과 버퍼 관리
- 실시간 스트리밍 파이프라인 구축

### [5장. OpenCV 연동 실전 가이드](docs/chapters/05-opencv-integration.md)
- OpenCV 환경 구축 (vcpkg, NuGet)
- OpenCvSharp vs EmguCV vs 직접 P/Invoke
- 실시간 영상 처리 파이프라인
- 성능 프로파일링과 최적화

### [6장. 메모리 관리 심화](docs/chapters/06-memory-management.md)
- RAII vs IDisposable 패턴
- 스택 vs 힙 메모리 전략
- 메모리 누수 탐지와 디버깅
- 커스텀 메모리 할당자 활용

### [7장. 고급 주제와 베스트 프랙티스](docs/chapters/07-advanced-topics.md)
- 멀티스레딩: .NET Task vs C++ std::thread
- SIMD 최적화 (.NET Intrinsics vs C++)
- 예외 처리 전략 (SEH vs CLR Exception)
- 디버깅 도구와 프로파일러

### [8장. 실전 프로젝트 케이스 스터디](docs/chapters/08-case-studies.md)
- 고성능 이미지 처리 서비스
- 실시간 비디오 스트리밍 서버
- 과학 계산 라이브러리 래핑
- 게임 엔진 플러그인 개발

## 🚀 예제 코드

모든 예제 코드는 `examples/` 디렉토리에서 확인할 수 있습니다.

- `examples/interop/` - P/Invoke, C++/CLI 예제
- `examples/unsafe/` - Unsafe 코드 및 포인터 예제
- `examples/networking/` - 네트워크 통신 최적화 예제
- `examples/opencv/` - OpenCV 연동 예제
- `examples/performance/` - 성능 최적화 예제

## 🔧 환경 요구사항

- .NET 6.0 이상
- Visual Studio 2022 (C++ 워크로드 포함)
- CMake 3.20 이상
- vcpkg (패키지 관리)

## 📚 참고 자료

- [Microsoft C++/CLI 문서](https://docs.microsoft.com/en-us/cpp/dotnet/)
- [.NET Platform Invoke 문서](https://docs.microsoft.com/en-us/dotnet/standard/native-interop/)
- [C++ 표준 문서](https://isocpp.org/)

## 📝 라이선스

MIT License

---

**대상 독자**: 고급 .NET 개발자, C++ 통합을 고려하는 아키텍트, 성능 최적화가 필요한 개발자
