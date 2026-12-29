#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let source = &a[0..2];
    a[1..].copy_from_slice(source);
    a[1]
}
fn main() { std::process::exit(run()); }
