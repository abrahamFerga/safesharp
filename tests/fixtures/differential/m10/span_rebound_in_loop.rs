#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let mut b: Box<[i32]> = Box::new([4, 5, 6]);
    let mut n = 0;
    let mut x: &mut [i32] = &mut a[..];
    let mut y: &mut [i32] = &mut b[..];
    x = &mut y[..];
    while n < 2 {
        n += 1;
        y = &mut x[1..];
    }
    let z = &mut y[..];
    z[0] = 7;
    z[0] + b[2]
}
fn main() { std::process::exit(run()); }
