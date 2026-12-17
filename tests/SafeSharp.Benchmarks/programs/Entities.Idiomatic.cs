struct Entity { public int Position; public int Velocity; }

static class Program
{
    static void Move(ref Entity entity, int wall)
    {
        entity.Position += entity.Velocity;
        if (entity.Position > wall) { entity.Position = 2 * wall - entity.Position; entity.Velocity = -entity.Velocity; }
        if (entity.Position < -wall) { entity.Position = -2 * wall - entity.Position; entity.Velocity = -entity.Velocity; }
    }

    static int Main()
    {
        const int Wall = 100_000;
        var entities = new Entity[10_000];
        for (int i = 0; i < entities.Length; i++)
        {
            entities[i].Position = Wrap((long)i * 7919, Wall);
            entities[i].Velocity = Wrap((long)i * 37, 500);
        }

        for (int step = 0; step < 1_000; step++)
        {
            foreach (ref var entity in System.MemoryExtensions.AsSpan(entities)) { Move(ref entity, Wall); }
        }

        int sum = 17;
        foreach (var entity in entities) { sum = sum * 31 + entity.Position; }
        foreach (var entity in entities) { sum = sum * 31 + entity.Velocity; }
        return sum == 172_077_018 ? 42 : 1;
    }

    static int Wrap(long value, int limit) => (int)((value + limit) % (2 * limit + 1)) - limit;
}
