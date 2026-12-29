#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let mut b: Box<[i32]> = Box::new([4]);
    let span: &[i32] = if a.len() > b.len() { &a[..] } else { &b[..] };
    b[0] = 5;
    span[0] + a[0]
}
fn main() { std::process::exit(run()); }
