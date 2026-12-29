#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let all = &mut a[..];
    let first = &mut all[..1];
    let second = &mut all[1..];
    first[0] = second[0];
    a[0]
}
fn main() { std::process::exit(run()); }
