#![allow(unused, non_snake_case)]
fn local<'a>() -> &'a [i32] { let a: Box<[i32]> = Box::new([1, 2, 3]); &a[..] }
fn run() -> i32 {
    local()[0]
}
fn main() { std::process::exit(run()); }
