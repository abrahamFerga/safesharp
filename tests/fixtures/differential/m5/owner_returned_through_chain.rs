#![allow(unused, non_snake_case)]
struct Text { Length: i32, Last: &'static str }
fn Append(mut text: Text, part: &'static str) -> Text { text.Length += part.len() as i32; text.Last = part; text }
fn Create() -> Text { Append(Append(Text { Length: 0, Last: "" }, "ab"), "cde") }
fn main() {
    let mut text = Create();
    text = Append(text, "fghi");
    let other = text;
    std::process::exit(other.Length * 10 + other.Last.len() as i32);
}
