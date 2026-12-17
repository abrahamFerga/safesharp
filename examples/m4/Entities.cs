// Moves entities between two walls and returns 42 if the checksum of the final state is right.
static class Program
{
    // The values run through -limit..limit, so they need no division.
    static int[] Spread(int count, int step, int limit)
    {
        var values = new int[count];
        int value = 0;
        int i = 0;
        while (i < values.Length)
        {
            values[i] = value;
            value = value + step;
            while (value > limit) { value = value - 2 * limit - 1; }
            i = i + 1;
        }
        return values;
    }

    static void Move(ref int position, ref int velocity, in int wall)
    {
        position = position + velocity;
        if (position > wall) { position = 2 * wall - position; velocity = -velocity; }
        if (position < -wall) { position = -2 * wall - position; velocity = -velocity; }
    }

    static int Checksum(int[] values, int seed)
    {
        int sum = seed;
        int i = 0;
        while (i < values.Length)
        {
            sum = sum * 31 + values[i];
            i = i + 1;
        }
        return sum;
    }

    static int Main()
    {
        int count = 10000;
        int wall = 100000;
        int[] positions = Spread(count, 7919, wall);
        int[] velocities = Spread(count, 37, 500);
        int step = 0;
        while (step < 1000)
        {
            int i = 0;
            while (i < count)
            {
                Move(ref positions[i], ref velocities[i], in wall);
                i = i + 1;
            }
            step = step + 1;
        }

        int sum = Checksum(velocities, Checksum(positions, 17));
        if (sum == 172077018) { return 42; }
        return 1;
    }
}
