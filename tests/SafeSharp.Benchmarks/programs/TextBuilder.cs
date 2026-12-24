using System.Text;

// 20,000 texts of 100 numbers each, built with a StringBuilder that is used again, and then read character by character.
static class Program
{
    static int Main()
    {
        var text = new StringBuilder();
        int commas = 0;
        int sum = 0;
        for (int round = 0; round < 20000; round++)
        {
            text.Clear();
            for (int i = 0; i < 100; i++)
            {
                text.Append(round * i).Append(',').Append("ab");
            }

            string line = text.ToString();
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == ',')
                {
                    commas++;
                }
            }

            sum = sum * 31 + line.Length;
        }

        return commas == 2000000 && sum != 0 ? 42 : 1;
    }
}
