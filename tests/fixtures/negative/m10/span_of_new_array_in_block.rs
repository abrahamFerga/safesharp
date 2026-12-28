#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let mut span = &mut a[..];
    if span.len() == 3 {
        let mut new: Box<[i32]> = Box::new([0; 2]);
        span = &mut new[..];
    }
    span[0]
}
fn main() { std::process::exit(run()); }
