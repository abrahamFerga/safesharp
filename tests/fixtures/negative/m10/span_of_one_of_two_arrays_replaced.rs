#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1]);
    let mut b: Box<[i32]> = Box::new([2]);
    let span: &mut [i32] = if std::env::args().count() > 1 { &mut a[..] } else { &mut b[..] };
    b = Box::new([3]);
    span[0]
}
fn main() { std::process::exit(run()); }
