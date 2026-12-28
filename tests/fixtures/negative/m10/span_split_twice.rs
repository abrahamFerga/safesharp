#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let all = &mut a[..];
    let (first, _) = all.split_at_mut(1);
    let (other, _) = all.split_at_mut(2);
    first[0] = other[1];
    a[0]
}
fn main() { std::process::exit(run()); }
