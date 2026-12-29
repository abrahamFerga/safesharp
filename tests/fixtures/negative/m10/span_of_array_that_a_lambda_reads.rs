#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let first = || a[0];
    let span: &mut [i32] = &mut a[..];
    span[0] = 5;
    first()
}
fn main() { std::process::exit(run()); }
