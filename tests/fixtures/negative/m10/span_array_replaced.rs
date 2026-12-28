#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let span = &a[1..];
    a = Box::new([0]);
    span[0] + a.len() as i32
}
fn main() { std::process::exit(run()); }
