#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let mut b: Box<[i32]> = Box::new([4]);
    let mut span = &a[..];
    let mut sum = 0;
    for i in 0..2 {
        b[0] = i;
        sum += span[0];
        span = &b[..];
    }
    sum
}
fn main() { std::process::exit(run()); }
