#![allow(unused, non_snake_case)]
struct Node { Value: i32, Next: Option<Box<Node>> }
struct Parsed { List: Option<Box<Node>>, Length: i32 }
struct ParseError { Message: Option<String>, Position: i32 }
enum ParseResult { Parsed(Parsed), ParseError(ParseError) }
fn error(message: Option<String>, position: i32) -> ParseResult { ParseResult::ParseError(ParseError { Message: message, Position: position }) }
fn Parse(text: &str) -> ParseResult {
    if text.is_empty() { return error(None, 0); }
    let mut list = None;
    for (i, c) in text.bytes().enumerate() {
        if c < b'0' || c > b'9' { return error(Some(format!("'{}' is no digit", c)), i as i32); }
        list = Some(Box::new(Node { Value: (c - b'0') as i32, Next: list }));
    }
    ParseResult::Parsed(Parsed { List: list, Length: text.len() as i32 })
}
fn ListOf(result: ParseResult) -> Option<Box<Node>> {
    match result {
        ParseResult::Parsed(parsed) => return parsed.List,
        ParseResult::ParseError(error) => { print!("error at {}\r\n", error.Position); return None; }
    }
}
fn AndThen(first: ParseResult, text: &str) -> ParseResult {
    let ParseResult::Parsed(parsed) = first else { return first; };
    let second = Parse(text);
    if let ParseResult::Parsed(mut more) = second {
        let last = more.List;
        if let Some(mut last) = last { last.Next = parsed.List; more.Length += parsed.Length; more.List = Some(last); } else { more.List = None; }
        return ParseResult::Parsed(more);
    }
    second
}
fn main() {
    let list = ListOf(AndThen(Parse("12"), "3"));
    print!("{}\r\n", list.map_or(0, |n| n.Value));
    ListOf(Parse(""));
}
