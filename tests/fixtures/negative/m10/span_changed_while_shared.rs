#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let span = &mut a[..];
    let shared: &[i32] = &span[..];
    span[0] = 4;
    shared[0]
}
fn main() { std::process::exit(run()); }
