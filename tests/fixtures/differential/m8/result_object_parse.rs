#![allow(unused, non_snake_case)]
#[derive(Debug)]
struct Tree { Value: i32, Left: Option<Box<Tree>>, Right: Option<Box<Tree>> }
impl Tree { fn Sum(&self) -> i32 { self.Value + self.Left.as_ref().map_or(0, |t| t.Sum()) + self.Right.as_ref().map_or(0, |t| t.Sum()) } }
#[derive(Debug, Clone, Copy)]
struct ParseError { Position: usize, Expected: &'static str }
struct Parser<'a> { text: &'a [u8], next: usize }
impl Parser<'_> {
    fn Parse(&mut self) -> Result<Box<Tree>, ParseError> {
        let tree = self.ParseTree();
        if tree.is_ok() && self.next < self.text.len() { return Err(self.Expected("the end")); }
        tree
    }
    fn ParseTree(&mut self) -> Result<Box<Tree>, ParseError> {
        if !self.Skip(b'(') { return Err(self.Expected("'('")); }
        let value = self.ParseNumber();
        if value.is_err() { return Err(value.unwrap_err()); }
        let left = self.ParseChild();
        if let Err(error) = left { return Err(error); }
        let right = self.ParseChild();
        if right.is_err() { return Err(right.unwrap_err()); }
        if !self.Skip(b')') { return Err(self.Expected("')'")); }
        Ok(Box::new(Tree { Value: value.unwrap(), Left: left.unwrap(), Right: right.unwrap() }))
    }
    fn ParseChild(&mut self) -> Result<Option<Box<Tree>>, ParseError> {
        if self.Skip(b'.') { return Ok(None); }
        let tree = self.ParseTree();
        if tree.is_err() { return Err(tree.unwrap_err()); }
        Ok(Some(tree.unwrap()))
    }
    fn ParseNumber(&mut self) -> Result<i32, ParseError> {
        let start = self.next;
        let mut value = 0;
        while self.next < self.text.len() && self.text[self.next].is_ascii_digit() { value = value * 10 + (self.text[self.next] - b'0') as i32; self.next += 1; }
        if self.next == start { return Err(self.Expected("a number")); }
        self.SkipSpace();
        Ok(value)
    }
    fn Expected(&self, what: &'static str) -> ParseError { ParseError { Position: self.next, Expected: what } }
    fn Skip(&mut self, c: u8) -> bool {
        if self.next == self.text.len() || self.text[self.next] != c { return false; }
        self.next += 1;
        self.SkipSpace();
        true
    }
    fn SkipSpace(&mut self) { while self.next < self.text.len() && self.text[self.next] == b' ' { self.next += 1; } }
}
fn Describe(result: &Result<Box<Tree>, ParseError>) -> String {
    match result { Ok(ok) => format!("sum {}", ok.Sum()), Err(err) => format!("{} expected at {}", err.Expected, err.Position) }
}
fn main() {
    let mut all = None;
    for text in ["(1 . .)", "(1", ""] {
        let result = Parser { text: text.as_bytes(), next: 0 }.Parse();
        println!("{}", Describe(&result));
        if result.is_err() { continue; }
        all = Some(Box::new(Tree { Value: 100, Left: all, Right: Some(result.unwrap()) }));
    }
}
