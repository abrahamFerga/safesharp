#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let n = 3;
    let mut span = "abc";
    if n > 2 { let text = n.to_string(); span = &text[..]; }
    span.len() as i32
}
fn main() { std::process::exit(run()); }
