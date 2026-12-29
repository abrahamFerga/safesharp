#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut span = "";
    for i in 0..2 {
        let text = i.to_string();
        span = &text[..];
    }
    span.len() as i32
}
fn main() { std::process::exit(run()); }
