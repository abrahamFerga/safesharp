#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let first = &mut a[..];
    let second = &mut a[..];
    first[0] = 5;
    second[0]
}
fn main() { std::process::exit(run()); }
