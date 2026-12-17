# Diagnostics

Codes are stable. Messages may improve. Errors and warnings of the official C# compiler keep their own `CSxxxx` code.

| Code | Meaning | Exit code |
| --- | --- | --- |
| CSxxxx | Reported by the official C# compiler. Errors reject the program; warnings do not. | 1 (errors) |
| SS001 | The source file cannot be read. | 3 |
| SS002 | The source file is not valid UTF-8, or UTF-16 with a byte order mark. | 1 |
| SS100 | Valid C# that is outside the supported subset. | 1 |
| SS101 | The entry point is not `static int Main()` in a class named `Program`. | 1 |
| SS102 | A call closes a cycle in the call graph (recursion). | 1 |
| SS103 | The program exceeds a size limit: 250 nested syntax levels, 1,024 fields per class, or 1,024 parameters per method. | 1 |
| SS200 | An owner is used after it was moved. | 1 |
| SS201 | An owner is moved while it is borrowed. | 1 |
| SS202 | A new reference conflicts with an existing one to the same variable. | 1 |
| SS204 | An owner is used although it was moved on some path to this point. | 1 |
| SS206 | Call to a method that is not declared in the program, such as a BCL method. | 1 |
| SS207 | An owner is assigned while it still owns an object, including `a = a`. | 1 |
| SS208 | A variable is read or assigned while a reference to it forbids that. | 1 |
| SS300 | The native toolchain is missing, has the wrong version or failed, or the output cannot be written. | 3 |
| SS900 | Internal compiler error. Always a SafeSharp bug. | 3 |

A native program that fails at run time writes `safesharp: ` and the reason to standard error and ends with exit status 134. See [ADR-0007](decisions/ADR-0007-arrays.md).

SS203 and SS205 are reserved for escaping loans and drops (docs/02).

Files with tens of thousands of nesting levels can end the compiler with a stack overflow and without a diagnostic, see [ADR-0001](decisions/ADR-0001-scope.md).

Redirected output is UTF-8 without a byte order mark.

Text format, on standard error: `file(line,column): error CODE: message`.

JSON format (`--diagnostics-format json`), on standard output. Lines and columns start at 1; location fields are null when a diagnostic has no location.

~~~json
{
  "formatVersion": 1,
  "diagnostics": [
    {
      "code": "SS100",
      "severity": "error",
      "message": "not supported: C# syntax 'DivideExpression'",
      "file": "Program.cs",
      "startLine": 1,
      "startColumn": 51,
      "endLine": 1,
      "endColumn": 57
    }
  ]
}
~~~
