#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut text = 12.to_string();
    let span = &text[..];
    text = String::from("x");
    span.len() as i32 + span.as_bytes()[0] as i32
}
fn main() { std::process::exit(run()); }
