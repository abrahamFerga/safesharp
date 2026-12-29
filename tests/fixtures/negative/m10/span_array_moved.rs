#![allow(unused, non_snake_case)]
fn take(a: Box<[i32]>) -> i32 { a.len() as i32 }
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let span = &a[..];
    let length = take(a);
    span[0] + length
}
fn main() { std::process::exit(run()); }
