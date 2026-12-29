#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let span = &mut a[..];
    let first = &mut span[0];
    span.fill(3);
    *first
}
fn main() { std::process::exit(run()); }
