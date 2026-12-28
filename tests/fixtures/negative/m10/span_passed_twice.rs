#![allow(unused, non_snake_case)]
fn both(first: &mut [i32], second: &mut [i32]) -> i32 { first[0] + second[0] }
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let span = &mut a[..];
    both(span, span)
}
fn main() { std::process::exit(run()); }
