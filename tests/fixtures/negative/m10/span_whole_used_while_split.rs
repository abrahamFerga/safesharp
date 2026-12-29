#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    let all = &mut a[..];
    let (first, second) = all.split_at_mut(1);
    let x = *all.first().unwrap();
    second[0] = first[0] + x;
    a[1]
}
fn main() { std::process::exit(run()); }
