#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let span: &mut [i32] = &mut a[..];
    a = Box::new([1]);
    span[0] = 5;
    a[0]
}
fn main() { std::process::exit(run()); }
