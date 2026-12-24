use std::io::{BufRead, Read, Write};

// The tool of examples/v01 with the same steps: one line at a time, tokens, a tree with a text for each scalar, and the
// whole output in memory before it is written. Text is UTF-8, as is usual in Rust, where C# has UTF-16; columns and
// widths still count UTF-16 units.

const MAX_DEPTH: usize = 512;
const LINE_WIDTH: usize = 80;

#[derive(Clone, Copy, PartialEq)]
enum Kind { End, OpenBrace, CloseBrace, OpenBracket, CloseBracket, Colon, Comma, Text, Number, Word }

#[derive(Clone, Copy)]
struct Token { kind: Kind, line: usize, start: usize, end: usize, column: usize }

struct Error { message: &'static str, line: usize, column: usize }

enum Value { Scalar(String), Items(Vec<Value>), Members(Vec<(String, Value)>) }

fn width(text: &str) -> usize { if text.is_ascii() { text.len() } else { text.encode_utf16().count() } }

struct Lexer<R: BufRead> { input: R, line: String, number: usize, index: usize }

impl<R: BufRead> Lexer<R> {
    fn new(input: R) -> Self {
        let mut lexer = Lexer { input, line: String::new(), number: 1, index: 0 };
        lexer.read_line();
        if lexer.line.starts_with('\u{feff}') { lexer.line.drain(..3); }
        lexer
    }

    fn read_line(&mut self) -> bool {
        self.line.clear();
        if self.input.read_line(&mut self.line).unwrap() == 0 { return false; }
        if self.line.ends_with('\n') { self.line.pop(); }
        if self.line.ends_with('\r') { self.line.pop(); }
        true
    }

    fn at(&self, index: usize) -> u8 { self.line.as_bytes().get(index).copied().unwrap_or(0) }

    fn skip_white_space(&mut self) -> bool {
        loop {
            while matches!(self.at(self.index), b' ' | b'\t') { self.index += 1; }
            if self.index < self.line.len() { return true; }
            let last = std::mem::take(&mut self.line);
            if !self.read_line() { self.line = last; return false; }
            self.number += 1;
            self.index = 0;
        }
    }

    fn next(&mut self) -> Result<Token, Error> {
        if !self.skip_white_space() { return Ok(self.end(Kind::End, self.index)); }
        let after = self.index + 1;
        match self.at(self.index) {
            b'{' => Ok(self.end(Kind::OpenBrace, after)),
            b'}' => Ok(self.end(Kind::CloseBrace, after)),
            b'[' => Ok(self.end(Kind::OpenBracket, after)),
            b']' => Ok(self.end(Kind::CloseBracket, after)),
            b':' => Ok(self.end(Kind::Colon, after)),
            b',' => Ok(self.end(Kind::Comma, after)),
            b'"' => self.read_string(),
            b'-' | b'0'..=b'9' => self.read_number(),
            b'a'..=b'z' | b'A'..=b'Z' => self.read_word(),
            _ => Err(self.fail("this character can only be inside a string", self.index)),
        }
    }

    fn read_string(&mut self) -> Result<Token, Error> {
        let mut i = self.index + 1;
        while i < self.line.len() {
            match self.at(i) {
                b'"' => return Ok(self.end(Kind::Text, i + 1)),
                0..=31 => return Err(self.fail("a control character in a string must be written as an escape sequence", i)),
                b'\\' => match self.escape_length(i) {
                    Some(length) => i += length,
                    None => return Err(self.fail("this is not a valid escape sequence", i)),
                },
                _ => i += 1,
            }
        }
        Err(self.fail("this string has no closing quote on its line", self.index))
    }

    fn escape_length(&self, start: usize) -> Option<usize> {
        match self.at(start + 1) {
            b'"' | b'\\' | b'/' | b'b' | b'f' | b'n' | b'r' | b't' => Some(2),
            b'u' if (start + 2..start + 6).all(|i| self.at(i).is_ascii_hexdigit()) => Some(6),
            _ => None,
        }
    }

    fn skip_digits(&self, mut index: usize) -> usize {
        while self.at(index).is_ascii_digit() { index += 1; }
        index
    }

    fn read_number(&mut self) -> Result<Token, Error> {
        const DIGIT: &str = "a digit is expected here";
        let mut start = if self.at(self.index) == b'-' { self.index + 1 } else { self.index };
        let mut end = self.skip_digits(start);
        if end == start { return Err(self.fail(DIGIT, start)); }
        if self.at(start) == b'0' && end > start + 1 { return Err(self.fail("a number cannot start with an extra 0", start)); }
        if self.at(end) == b'.' {
            start = end + 1;
            end = self.skip_digits(start);
            if end == start { return Err(self.fail(DIGIT, start)); }
        }
        if matches!(self.at(end), b'e' | b'E') {
            start = if matches!(self.at(end + 1), b'+' | b'-') { end + 2 } else { end + 1 };
            end = self.skip_digits(start);
            if end == start { return Err(self.fail(DIGIT, start)); }
        }
        Ok(self.end(Kind::Number, end))
    }

    fn read_word(&mut self) -> Result<Token, Error> {
        let mut end = self.index;
        while self.at(end).is_ascii_alphabetic() { end += 1; }
        match &self.line[self.index..end] {
            "true" | "false" | "null" => Ok(self.end(Kind::Word, end)),
            _ => Err(self.fail("only true, false and null can be written without quotes", self.index)),
        }
    }

    fn end(&mut self, kind: Kind, end: usize) -> Token {
        let token = Token { kind, line: self.number, start: self.index, end, column: self.index };
        self.index = end;
        token
    }

    fn column(&self, index: usize) -> usize { width(&self.line[..index]) + 1 }

    fn fail(&self, message: &'static str, index: usize) -> Error {
        Error { message, line: self.number, column: self.column(index.min(self.line.len())) + index.saturating_sub(self.line.len()) }
    }
}

struct Parser<R: BufRead> { lexer: Lexer<R>, token: Token }

impl<R: BufRead> Parser<R> {
    fn parse(input: R) -> Result<Value, Error> {
        let mut lexer = Lexer::new(input);
        let token = lexer.next()?;
        let mut parser = Parser { lexer, token };
        let value = parser.value(1)?;
        parser.advance()?;
        if parser.token.kind == Kind::End { Ok(value) } else { Err(parser.fail("the input must end after the first value")) }
    }

    fn text(&self) -> String { self.lexer.line[self.token.start..self.token.end].to_string() }

    fn value(&mut self, depth: usize) -> Result<Value, Error> {
        match self.token.kind {
            Kind::Text | Kind::Number | Kind::Word => Ok(Value::Scalar(self.text())),
            Kind::OpenBracket | Kind::OpenBrace if depth > MAX_DEPTH => Err(self.fail("arrays and objects can be nested 512 levels deep at most")),
            Kind::OpenBracket => self.array(depth),
            Kind::OpenBrace => self.object(depth),
            _ => Err(self.fail("a value is expected here")),
        }
    }

    fn array(&mut self, depth: usize) -> Result<Value, Error> {
        let mut items = Vec::new();
        self.advance()?;
        if self.token.kind == Kind::CloseBracket { return Ok(Value::Items(items)); }
        loop {
            let item = self.value(depth + 1)?;
            self.advance()?;
            items.push(item);
            match self.token.kind {
                Kind::CloseBracket => return Ok(Value::Items(items)),
                Kind::Comma => self.advance()?,
                _ => return Err(self.fail("',' or ']' is expected here")),
            }
        }
    }

    fn object(&mut self, depth: usize) -> Result<Value, Error> {
        let mut members = Vec::new();
        self.advance()?;
        if self.token.kind == Kind::CloseBrace { return Ok(Value::Members(members)); }
        loop {
            if self.token.kind != Kind::Text { return Err(self.fail("a name in double quotes is expected here")); }
            let name = self.text();
            self.advance()?;
            if self.token.kind != Kind::Colon { return Err(self.fail("':' is expected here")); }
            self.advance()?;
            let value = self.value(depth + 1)?;
            self.advance()?;
            members.push((name, value));
            match self.token.kind {
                Kind::CloseBrace => return Ok(Value::Members(members)),
                Kind::Comma => self.advance()?,
                _ => return Err(self.fail("',' or '}' is expected here")),
            }
        }
    }

    fn advance(&mut self) -> Result<(), Error> {
        self.token = self.lexer.next()?;
        Ok(())
    }

    fn fail(&self, message: &'static str) -> Error {
        let message = if self.token.kind == Kind::End { "the input ends too early" } else { message };
        Error { message, line: self.token.line, column: self.lexer.column(self.token.column) }
    }
}

#[derive(Default)]
struct Writer { output: String, line_start: usize, depth: usize }

impl Writer {
    fn write(&mut self, value: &Value) {
        match value {
            Value::Scalar(text) => self.output.push_str(text),
            Value::Items(items) => self.array(items),
            Value::Members(members) => self.object(members),
        }
    }

    fn array(&mut self, items: &[Value]) {
        if self.fits(items) {
            self.output.push('[');
            for (i, item) in items.iter().enumerate() {
                if i > 0 { self.output.push_str(", "); }
                if let Value::Scalar(text) = item { self.output.push_str(text); }
            }
            self.output.push(']');
            return;
        }
        self.open('[');
        for (i, item) in items.iter().enumerate() {
            self.start_item(i);
            self.write(item);
        }
        self.close(']');
    }

    fn object(&mut self, members: &[(String, Value)]) {
        if members.is_empty() { self.output.push_str("{}"); return; }
        self.open('{');
        for (i, (name, value)) in members.iter().enumerate() {
            self.start_item(i);
            self.output.push_str(name);
            self.output.push_str(": ");
            self.write(value);
        }
        self.close('}');
    }

    fn fits(&self, items: &[Value]) -> bool {
        let mut total = width(&self.output[self.line_start..]) + 2;
        for (i, item) in items.iter().enumerate() {
            let Value::Scalar(text) = item else { return false };
            total += width(text) + if i == 0 { 0 } else { 2 };
            if total > LINE_WIDTH { return false; }
        }
        true
    }

    fn open(&mut self, bracket: char) { self.output.push(bracket); self.depth += 1; }

    fn start_item(&mut self, index: usize) {
        if index > 0 { self.output.push(','); }
        self.start_line();
    }

    fn close(&mut self, bracket: char) { self.depth -= 1; self.start_line(); self.output.push(bracket); }

    fn start_line(&mut self) {
        self.output.push_str(if cfg!(windows) { "\r\n" } else { "\n" });
        self.line_start = self.output.len();
        for _ in 0..self.depth * 2 { self.output.push(' '); }
    }
}

fn program() -> i32 {
    let end = if cfg!(windows) { "\r\n" } else { "\n" };
    let input = std::io::BufReader::new(std::io::stdin().lock().take(u64::MAX));
    let (text, status) = match Parser::parse(input) {
        Err(error) => (format!("error: line {}, column {}: {}{end}", error.line, error.column, error.message), 1),
        Ok(value) => {
            let mut writer = Writer::default();
            writer.write(&value);
            writer.output.push_str(end);
            (writer.output, 0)
        }
    };
    let mut output = std::io::stdout().lock();
    output.write_all(text.as_bytes()).unwrap();
    output.flush().unwrap();
    status
}
