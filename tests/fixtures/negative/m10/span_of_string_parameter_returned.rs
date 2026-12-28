#![allow(unused, non_snake_case)]
fn tail<'a>(text: String) -> &'a str { &text[1..] }
fn run() -> i32 {
    tail(String::from("abc")).len() as i32
}
fn main() { std::process::exit(run()); }
