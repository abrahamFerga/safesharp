using System;

namespace Particles;

internal struct Vector
{
    public double X;
    public double Y;
    public double Z;

    public Vector(double x, double y, double z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    public readonly double LengthSquared => X * X + Y * Y + Z * Z;

    public static Vector operator +(Vector a, Vector b) => new Vector(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    public static Vector operator -(Vector a, Vector b) => new Vector(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    public static Vector operator *(Vector a, double factor) => new Vector(a.X * factor, a.Y * factor, a.Z * factor);
}

internal struct Body
{
    public Vector Position;
    public Vector Velocity;
    public double Mass;
}

// Bodies that attract each other, starting from pseudorandom positions.
internal sealed class Simulation
{
    private const double Softening = 0.01;

    private readonly Body[] bodies;

    public Simulation(int count, ulong seed)
    {
        bodies = new Body[count];
        var random = new Random(seed);
        for (int i = 0; i < bodies.Length; i++)
        {
            bodies[i] = new Body
            {
                Position = new Vector(random.Next(), random.Next(), random.Next()),
                Velocity = new Vector(random.Next(), random.Next(), random.Next()) * 0.1,
                Mass = 0.5 + random.Next(),
            };
        }
    }

    public double Energy
    {
        get
        {
            double energy = 0;
            for (int i = 0; i < bodies.Length; i++)
            {
                energy += 0.5 * bodies[i].Mass * bodies[i].Velocity.LengthSquared;
                for (int j = i + 1; j < bodies.Length; j++)
                {
                    var distance = bodies[i].Position - bodies[j].Position;
                    energy -= bodies[i].Mass * bodies[j].Mass / Math.Sqrt(distance.LengthSquared + Softening);
                }
            }

            return energy;
        }
    }

    public void Step(double time)
    {
        for (int i = 0; i < bodies.Length; i++)
        {
            for (int j = i + 1; j < bodies.Length; j++)
            {
                var distance = bodies[i].Position - bodies[j].Position;
                double squared = distance.LengthSquared + Softening;
                var pull = distance * (time / (squared * Math.Sqrt(squared)));
                bodies[i].Velocity -= pull * bodies[j].Mass;
                bodies[j].Velocity += pull * bodies[i].Mass;
            }
        }

        for (int i = 0; i < bodies.Length; i++)
        {
            ref Body body = ref bodies[i];
            body.Position += body.Velocity * time;
        }
    }
}

// SplitMix64.
internal struct Random
{
    private ulong state;

    public Random(ulong seed)
    {
        state = seed;
    }

    // From 0 up to but excluding 1.
    public double Next()
    {
        state += 0x9E3779B97F4A7C15;
        ulong mixed = (state ^ (state >> 30)) * 0xBF58476D1CE4E5B9;
        mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EB;
        mixed ^= mixed >> 31;
        return (mixed >> 11) * (1.0 / (1UL << 53));
    }
}

internal static class Program
{
    private static void Main()
    {
        var simulation = new Simulation(count: 64, seed: 2024);
        Console.WriteLine($"energy before: {(long)(simulation.Energy * 1_000_000_000)} e-9");
        for (int step = 0; step < 200; step++)
        {
            simulation.Step(0.001);
        }

        Console.WriteLine($"energy after:  {(long)(simulation.Energy * 1_000_000_000)} e-9");
    }
}
