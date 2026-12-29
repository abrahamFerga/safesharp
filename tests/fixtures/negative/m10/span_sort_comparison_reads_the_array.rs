#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    a[..].sort_by(|x, y| (a[0] * (x - y)).cmp(&0));
    a[0]
}
fn main() { std::process::exit(run()); }
