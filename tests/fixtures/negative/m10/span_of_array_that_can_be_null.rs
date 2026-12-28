#![allow(unused, non_snake_case)]
fn first(a: Option<Box<[i32]>>) -> i32 { let span: &[i32] = &a[..]; span.len() as i32 }
fn run() -> i32 {
    first(None)
}
fn main() { std::process::exit(run()); }
