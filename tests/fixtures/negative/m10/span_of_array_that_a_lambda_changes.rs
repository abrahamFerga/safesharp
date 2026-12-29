#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let mut change = || a[0] = 4;
    let span: &[i32] = &a[..];
    change();
    span[0]
}
fn main() { std::process::exit(run()); }
