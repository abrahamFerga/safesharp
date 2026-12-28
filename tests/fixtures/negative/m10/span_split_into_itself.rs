#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let rest = &mut a[..];
    let (first, rest) = rest.split_at_mut(1);
    a[1] = 5;
    first[0] + rest[0]
}
fn main() { std::process::exit(run()); }
