#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let span: &[i32] = &a[..];
    let mut clear = || a[1..].fill(0);
    clear();
    span[1]
}
fn main() { std::process::exit(run()); }
