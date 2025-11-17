using System;
using System.Runtime.InteropServices;
using System.Text;

namespace PInvokeExample
{
    /// <summary>
    /// 기본 P/Invoke 예제
    /// </summary>
    public static class BasicPInvoke
    {
        // C 표준 라이브러리 함수 호출
        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int puts([MarshalAs(UnmanagedType.LPStr)] string str);

        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int strlen([MarshalAs(UnmanagedType.LPStr)] string str);

        public static void Demo()
        {
            Console.WriteLine("=== Basic P/Invoke Demo ===");

            string text = "Hello from C#!";
            puts(text);  // C 표준 라이브러리 호출

            int length = strlen(text);
            Console.WriteLine($"String length (from C): {length}");
        }
    }

    /// <summary>
    /// 구조체 마샬링 예제
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Point3D
    {
        public double X;
        public double Y;
        public double Z;

        public override string ToString() => $"({X}, {Y}, {Z})";
    }

    public static class StructMarshalExample
    {
        // 가상의 네이티브 함수 (실제로는 C++ DLL 필요)
        // [DllImport("MathLib.dll")]
        // public static extern double CalculateDistance(Point3D p1, Point3D p2);

        public static void Demo()
        {
            Console.WriteLine("\n=== Struct Marshal Demo ===");

            Point3D p1 = new Point3D { X = 1.0, Y = 2.0, Z = 3.0 };
            Point3D p2 = new Point3D { X = 4.0, Y = 5.0, Z = 6.0 };

            Console.WriteLine($"Point 1: {p1}");
            Console.WriteLine($"Point 2: {p2}");
            Console.WriteLine($"Struct size: {Marshal.SizeOf<Point3D>()} bytes");

            // 실제 네이티브 호출 예제
            // double distance = CalculateDistance(p1, p2);
            // Console.WriteLine($"Distance: {distance}");
        }
    }

    /// <summary>
    /// 문자열 마샬링 예제
    /// </summary>
    public static class StringMarshalExample
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetComputerName(StringBuilder buffer, ref int size);

        public static void Demo()
        {
            Console.WriteLine("\n=== String Marshal Demo ===");

            // Windows API 호출
            StringBuilder buffer = new StringBuilder(256);
            int size = buffer.Capacity;

            if (GetComputerName(buffer, ref size) != 0)
            {
                Console.WriteLine($"Computer Name: {buffer}");
            }
            else
            {
                Console.WriteLine("Failed to get computer name");
            }
        }
    }

    /// <summary>
    /// 배열 마샬링 예제
    /// </summary>
    public static unsafe class ArrayMarshalExample
    {
        public static void Demo()
        {
            Console.WriteLine("\n=== Array Marshal Demo ===");

            int[] numbers = { 1, 2, 3, 4, 5 };

            // 방법 1: fixed 사용
            fixed (int* ptr = numbers)
            {
                Console.WriteLine("Using fixed:");
                for (int i = 0; i < numbers.Length; i++)
                {
                    Console.WriteLine($"  numbers[{i}] = {ptr[i]}");
                }
            }

            // 방법 2: GCHandle 사용
            GCHandle handle = GCHandle.Alloc(numbers, GCHandleType.Pinned);
            try
            {
                IntPtr ptr = handle.AddrOfPinnedObject();
                Console.WriteLine($"\nArray address: 0x{ptr:X}");
            }
            finally
            {
                handle.Free();
            }
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("P/Invoke Examples\n");

            try
            {
                BasicPInvoke.Demo();
                StructMarshalExample.Demo();
                StringMarshalExample.Demo();

                unsafe
                {
                    ArrayMarshalExample.Demo();
                }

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
