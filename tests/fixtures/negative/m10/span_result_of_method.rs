#![allow(unused, non_snake_case)]
fn rest(s: &mut [i32]) -> &mut [i32] { &mut s[1..] }
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let rest = rest(&mut a);
    a[0] = 5;
    rest[0] = 6;
    a[1]
}
fn main() { std::process::exit(run()); }
