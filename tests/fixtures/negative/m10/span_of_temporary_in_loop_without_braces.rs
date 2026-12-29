#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut span: &mut [i32] = &mut [];
    for i in 0..2 { let mut a: Box<[i32]> = Box::new([i]); span = &mut a[..]; }
    span[0]
}
fn main() { std::process::exit(run()); }
