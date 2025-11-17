using System;
using System.Runtime.InteropServices;

namespace UnsafeExample
{
    /// <summary>
    /// Unsafe 포인터 기초 예제
    /// </summary>
    public static unsafe class PointerBasics
    {
        public static void Demo()
        {
            Console.WriteLine("=== Pointer Basics ===");

            int value = 42;
            int* ptr = &value;

            Console.WriteLine($"Value: {value}");
            Console.WriteLine($"Pointer address: 0x{(long)ptr:X}");
            Console.WriteLine($"Dereferenced value: {*ptr}");

            // 포인터로 값 수정
            *ptr = 100;
            Console.WriteLine($"Modified value: {value}");

            // 포인터 산술 연산
            int[] numbers = { 10, 20, 30, 40, 50 };
            fixed (int* pNumbers = numbers)
            {
                Console.WriteLine("\nArray access via pointer:");
                for (int i = 0; i < numbers.Length; i++)
                {
                    Console.WriteLine($"  *(pNumbers + {i}) = {*(pNumbers + i)}");
                }
            }
        }
    }

    /// <summary>
    /// Stackalloc 예제
    /// </summary>
    public static unsafe class StackAllocDemo
    {
        public static void Demo()
        {
            Console.WriteLine("\n=== Stackalloc Demo ===");

            // 스택에 배열 할당 (빠름!)
            int* stackArray = stackalloc int[10];

            Console.WriteLine("Initializing stack array:");
            for (int i = 0; i < 10; i++)
            {
                stackArray[i] = i * i;
                Console.WriteLine($"  stackArray[{i}] = {stackArray[i]}");
            }

            // Span<T>와 함께 사용 (안전함)
            Span<int> stackSpan = stackalloc int[10];
            for (int i = 0; i < stackSpan.Length; i++)
            {
                stackSpan[i] = i * 3;
            }

            Console.WriteLine("\nSpan<T> with stackalloc:");
            for (int i = 0; i < stackSpan.Length; i++)
            {
                Console.WriteLine($"  stackSpan[{i}] = {stackSpan[i]}");
            }
        }
    }

    /// <summary>
    /// 네이티브 메모리 할당 예제
    /// </summary>
    public static unsafe class NativeMemoryDemo
    {
        public static void Demo()
        {
            Console.WriteLine("\n=== Native Memory Demo ===");

            int size = 1024;
            byte* nativeMemory = (byte*)NativeMemory.Alloc((nuint)size);

            try
            {
                Console.WriteLine($"Allocated {size} bytes at 0x{(long)nativeMemory:X}");

                // 메모리 초기화
                for (int i = 0; i < size; i++)
                {
                    nativeMemory[i] = (byte)(i % 256);
                }

                Console.WriteLine("First 10 bytes:");
                for (int i = 0; i < 10; i++)
                {
                    Console.Write($"{nativeMemory[i]:X2} ");
                }
                Console.WriteLine();

                // Span으로 래핑
                Span<byte> span = new Span<byte>(nativeMemory, size);
                Console.WriteLine($"Span length: {span.Length}");
            }
            finally
            {
                NativeMemory.Free(nativeMemory);
                Console.WriteLine("Native memory freed");
            }
        }
    }

    /// <summary>
    /// 고성능 배열 처리 예제
    /// </summary>
    public static unsafe class HighPerformanceArrayProcessing
    {
        public static void ProcessArraySafe(int[] array)
        {
            for (int i = 0; i < array.Length; i++)
            {
                array[i] *= 2;
            }
        }

        public static void ProcessArrayUnsafe(int[] array)
        {
            fixed (int* ptr = array)
            {
                for (int i = 0; i < array.Length; i++)
                {
                    ptr[i] *= 2;
                }
            }
        }

        public static void Demo()
        {
            Console.WriteLine("\n=== High Performance Array Processing ===");

            const int size = 1_000_000;
            int[] array1 = new int[size];
            int[] array2 = new int[size];

            // 초기화
            for (int i = 0; i < size; i++)
            {
                array1[i] = i;
                array2[i] = i;
            }

            // Safe 버전 벤치마크
            var sw = System.Diagnostics.Stopwatch.StartNew();
            ProcessArraySafe(array1);
            sw.Stop();
            Console.WriteLine($"Safe version: {sw.ElapsedMilliseconds}ms");

            // Unsafe 버전 벤치마크
            sw.Restart();
            ProcessArrayUnsafe(array2);
            sw.Stop();
            Console.WriteLine($"Unsafe version: {sw.ElapsedMilliseconds}ms");

            // 결과 검증
            bool same = true;
            for (int i = 0; i < 10; i++)
            {
                if (array1[i] != array2[i])
                {
                    same = false;
                    break;
                }
            }
            Console.WriteLine($"Results match: {same}");
        }
    }

    /// <summary>
    /// 구조체 포인터 예제
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Vec3
    {
        public float X;
        public float Y;
        public float Z;

        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public override string ToString() => $"({X}, {Y}, {Z})";
    }

    public static unsafe class StructPointerDemo
    {
        public static float DotProduct(Vec3* a, Vec3* b)
        {
            return a->X * b->X + a->Y * b->Y + a->Z * b->Z;
        }

        public static void Demo()
        {
            Console.WriteLine("\n=== Struct Pointer Demo ===");

            Vec3 v1 = new Vec3(1, 2, 3);
            Vec3 v2 = new Vec3(4, 5, 6);

            Vec3* p1 = &v1;
            Vec3* p2 = &v2;

            Console.WriteLine($"v1: {v1}");
            Console.WriteLine($"v2: {v2}");

            float dot = DotProduct(p1, p2);
            Console.WriteLine($"Dot product: {dot}");

            // 포인터로 값 수정
            p1->X = 10;
            Console.WriteLine($"Modified v1: {v1}");
        }
    }

    class Program
    {
        static unsafe void Main(string[] args)
        {
            Console.WriteLine("Unsafe Code Examples\n");

            try
            {
                PointerBasics.Demo();
                StackAllocDemo.Demo();
                NativeMemoryDemo.Demo();
                HighPerformanceArrayProcessing.Demo();
                StructPointerDemo.Demo();

                Console.WriteLine("\n모든 예제 실행 완료!");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"오류 발생: {ex.Message}");
            }

            Console.WriteLine("\n아무 키나 누르면 종료합니다...");
            Console.ReadKey();
        }
    }
}
