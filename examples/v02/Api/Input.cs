namespace JsonFormat;

// The text of a request, line by line. The other files of the JSON tool are those of examples/v01.
internal sealed class Input
{
    private readonly string _text;
    private int _index;
    private bool _isAtEnd;

    public Input(string text)
    {
        _text = text;
    }

    // As Console.ReadLine: a line ends with \n, \r or both, and there is no line behind the last line end.
    public string? NextLine()
    {
        if (_isAtEnd || _index == _text.Length)
        {
            _isAtEnd = true;
            return null;
        }

        int start = _index;
        while (_index < _text.Length && _text[_index] is not ('\n' or '\r'))
        {
            _index++;
        }

        string line = _text.Substring(start, _index - start);
        if (_index < _text.Length)
        {
            bool isPair = _text[_index] == '\r' && _index + 1 < _text.Length && _text[_index + 1] == '\n';
            _index += isPair ? 2 : 1;
        }

        return line;
    }
}
