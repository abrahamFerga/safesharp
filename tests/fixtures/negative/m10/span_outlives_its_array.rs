#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let mut span = &a[..];
    {
        let inner: Box<[i32]> = Box::new([4]);
        span = &inner[..];
    }
    span[0]
}
fn main() { std::process::exit(run()); }
