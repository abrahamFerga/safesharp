#![allow(unused, non_snake_case)]
fn change(a: &Box<[i32]>) -> i32 { let span = &mut a[..]; span[0] = 1; a[0] }
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2, 3]);
    change(&a)
}
fn main() { std::process::exit(run()); }
