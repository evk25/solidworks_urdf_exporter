/*
Copyright (c) 2015 Stephen Brawner

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.  IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
*/

using MathNet.Numerics.LinearAlgebra;
using MathNet.Numerics.LinearAlgebra.Double;
using SolidWorks.Interop.sldworks;
using System;
using System.Collections.Generic;

namespace SW2URDF.Utilities
{
    public static class MathOps
    {
        public static double epsilon = 1e-15;

        public static T Max<T>(T d1, T d2, T d3) where T : IComparable<T>
        {
            return Max(new T[] { d1, d2, d3 });
        }

        public static T Max<T>(T[] array) where T : IComparable<T>
        {
            T result = default;
            if (array.Length > 0)
            {
                result = array[0];
                foreach (T t in array)
                {
                    result = Comparer<T>.Default.Compare(t, result) > 0 ? t : result;
                }
            }
            return result;
        }

        public static T Min<T>(T d1, T d2, T d3) where T : IComparable<T>
        {
            return Min(new T[] { d1, d2, d3 });
        }

        public static T Min<T>(T[] array) where T : IComparable<T>
        {
            T result = default;
            if (array.Length > 0)
            {
                result = array[0];
                foreach (T t in array)
                {
                    result = Comparer<T>.Default.Compare(t, result) < 0 ? t : result;
                }
            }
            return result;
        }

        public static T Envelope<T>(T value, T min, T max) where T : IComparable<T>
        {
            if (Comparer<T>.Default.Compare(value, max) > 0)
            {
                return max;
            }
            else if (Comparer<T>.Default.Compare(value, min) < 0)
            {
                return min;
            }
            else
            {
                return value;
            }
        }

        public static double[] ClosestPointOnLineToPoint(double[] point, double[] line, double[] pointOnLine)
        {
            if (point == null)
            {
                throw new ArgumentNullException(nameof(point));
            }
            if (line == null)
            {
                throw new ArgumentNullException(nameof(line));
            }
            if (pointOnLine == null)
            {
                throw new ArgumentNullException(nameof(pointOnLine));
            }
            if (point.Length != line.Length || point.Length != pointOnLine.Length)
            {
                throw new Exception("Points and line vectors are not the same length");
            }

            double denominator = 0;
            double numerator = 0;
            for (int i = 0; i < point.Length; i++)
            {
                denominator += line[i] * line[i];
                numerator += line[i] * (point[i] - pointOnLine[i]);
            }
            if (denominator < 1e-12)
            {
                return (double[])pointOnLine.Clone();
            }
            double k = numerator / denominator;
            double[] result = new double[point.Length];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = pointOnLine[i] + k * line[i];
            }
            return result;
        }

        public static double[] ClosestPointOnLineWithinBox(
            double xMin, double xMax, double yMin, double yMax, double zMin, double zMax,
            double[] line, double[] pointOnLine)
        {
            if (line == null)
            {
                throw new ArgumentNullException(nameof(line));
            }
            if (pointOnLine == null)
            {
                throw new ArgumentNullException(nameof(pointOnLine));
            }
            if (line.Length < 3 || pointOnLine.Length < 3)
            {
                throw new ArgumentException("Line and pointOnLine must have at least 3 elements.");
            }

            if (pointOnLine[0] >= xMin &&
                pointOnLine[0] <= xMax &&
                pointOnLine[1] >= yMin &&
                pointOnLine[1] <= yMax &&
                pointOnLine[2] >= zMin &&
                pointOnLine[2] <= zMax)
            {
                return (double[])pointOnLine.Clone();
            }

            double[] xs = { xMin, xMax };
            double[] ys = { yMin, yMax };
            double[] zs = { zMin, zMax };

            double[] bestPoint = null;
            double bestBoxDist = double.PositiveInfinity;
            double bestStartDist = double.PositiveInfinity;

            foreach (double x in xs)
            {
                foreach (double y in ys)
                {
                    foreach (double z in zs)
                    {
                        double[] candidate = ClosestPointOnLineToPoint(new double[] { x, y, z }, line, pointOnLine);
                        double[] clamped = new double[]
                        {
                            Envelope(candidate[0], xMin, xMax),
                            Envelope(candidate[1], yMin, yMax),
                            Envelope(candidate[2], zMin, zMax)
                        };
                        double boxDist = Distance2(candidate, clamped);
                        double startDist = Distance2(pointOnLine, candidate);

                        if (boxDist < bestBoxDist - 1e-12 ||
                            (Math.Abs(boxDist - bestBoxDist) <= 1e-12 && startDist < bestStartDist))
                        {
                            bestBoxDist = boxDist;
                            bestStartDist = startDist;
                            bestPoint = candidate;
                        }
                    }
                }
            }

            return bestPoint;
        }

       public static double[] GetXYZ(Matrix<double> m)
        {
            double[] XYZ = new double[3];
            XYZ[0] = m[0, 3]; XYZ[1] = m[1, 3]; XYZ[2] = m[2, 3];
            return XYZ;
        }

        public static double[] GetXYZ(MathTransform transform)
        {
            if (transform == null)
            {
                throw new ArgumentNullException(nameof(transform));
            }
            double[] data = (double[])transform.ArrayData;
            return new double[] { data[9], data[10], data[11] };
        }

        public static double[] GetRPY(Matrix<double> m)
        {
            double roll, pitch, yaw;
            if (Math.Abs(m[2, 0]) >= 1.0 - 1e-12)
            {
                // Gimbal Lock
                pitch = -Math.Asin(Math.Sign(m[2, 0]) * 1.0);
                roll = Math.Atan2(-m[1, 2], m[1, 1]);
                yaw = 0;
            }
            else
            {
                double clamped = Math.Max(-1.0, Math.Min(1.0, m[2, 0]));
                pitch = -Math.Asin(clamped);
                roll = Math.Atan2(m[2, 1], m[2, 2]);
                yaw = Math.Atan2(m[1, 0], m[0, 0]);
            }

            return new double[] { roll, pitch, yaw };
        }

        public static double[] GetRPY(MathTransform transform)
        {
            Matrix m = GetRotationMatrix(transform);
            return GetRPY(m);
        }

        public static Matrix<double> GetRotation(double[] RPY)
        {
            Matrix<double> RX = DenseMatrix.CreateIdentity(4);
            Matrix<double> RY = DenseMatrix.CreateIdentity(4);
            Matrix<double> RZ = DenseMatrix.CreateIdentity(4);

            RX[1, 1] = Math.Cos(RPY[0]);
            RX[1, 2] = -Math.Sin(RPY[0]);
            RX[2, 1] = Math.Sin(RPY[0]);
            RX[2, 2] = Math.Cos(RPY[0]);

            RY[0, 0] = Math.Cos(RPY[1]);
            RY[0, 2] = Math.Sin(RPY[1]);
            RY[2, 0] = -Math.Sin(RPY[1]);
            RY[2, 2] = Math.Cos(RPY[1]);

            RZ[0, 0] = Math.Cos(RPY[2]);
            RZ[0, 1] = -Math.Sin(RPY[2]);
            RZ[1, 0] = Math.Sin(RPY[2]);
            RZ[1, 1] = Math.Cos(RPY[2]);

            return RZ * RY * RX;
        }

        public static Matrix<double> GetTranslation(double[] XYZ)
        {
            Matrix<double> m = DenseMatrix.CreateIdentity(4);
            m[0, 3] = XYZ[0]; m[1, 3] = XYZ[1]; m[2, 3] = XYZ[2];
            return m;
        }

        public static Matrix<double> GetTransformation(double[] XYZ, double[] RPY)
        {
            Matrix<double> translation = GetTranslation(XYZ);
            Matrix<double> rotation = GetRotation(RPY);
            return translation * rotation;
        }

        public static Matrix GetRotationMatrix(MathTransform transform)
        {
            if (transform == null)
            {
                throw new ArgumentNullException(nameof(transform));
            }
            double[] data = (double[])transform.ArrayData;
            Matrix rot = new DenseMatrix(3);
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    rot.At(i, j, data[i + 3 * j]);
                }
            }

            return rot;
        }

        public static Matrix<double> GetTransformation(MathTransform transform)
        {
            if (transform == null)
            {
                throw new ArgumentNullException(nameof(transform));
            }
            double[] data = (double[])transform.ArrayData;
            Matrix<double> m = new DenseMatrix(4);

            m[0, 0] = data[0];
            m[1, 0] = data[1];
            m[2, 0] = data[2];
            m[0, 1] = data[3];
            m[1, 1] = data[4];
            m[2, 1] = data[5];
            m[0, 2] = data[6];
            m[1, 2] = data[7];
            m[2, 2] = data[8];

            m[0, 3] = data[9];
            m[1, 3] = data[10];
            m[2, 3] = data[11];
            m[3, 3] = 1.0;
            return m;
        }

        public static double[] PNorm(double[] array, double power)
        {
            if (array == null)
            {
                throw new ArgumentNullException(nameof(array));
            }
            if (power <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(power), "Power must be greater than zero.");
            }
            double[] result = (double[])array.Clone();
            double magnitude = 0;
            for (int i = 0; i < result.Length; i++)
            {
                magnitude += Math.Pow(Math.Abs(result[i]), power);
            }
            if (magnitude != 0)
            {
                magnitude = Math.Pow(magnitude, 1.0 / power);
                for (int i = 0; i < result.Length; i++)
                {
                    result[i] /= magnitude;
                }
            }
            return result;
        }

        public static double Distance2(double[] array1, double[] array2)
        {
            if (array1 == null)
            {
                throw new ArgumentNullException(nameof(array1));
            }
            if (array2 == null)
            {
                throw new ArgumentNullException(nameof(array2));
            }
            if (array1.Length != array2.Length)
            {
                throw new ArgumentException("Arrays must have the same length.");
            }
            double sqrdmag = 0;
            for (int i = 0; i < array1.Length; i++)
            {
                double d = array1[i] - array2[i];
                sqrdmag += d * d;
            }
            return sqrdmag;
        }

        public static double[] Threshold(double[] array, double minValue)
        {
            double[] result = (double[])array.Clone();
            for (int i = 0; i < array.Length; i++)
            {
                result[i] = (Math.Abs(array[i]) >= minValue) ? array[i] : 0;
            }
            return result;
        }
    }
}