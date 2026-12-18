#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Run() -> i32 {
    let mut b = Box::default();
    let a = &mut b;
    let value = &mut a.Value;
    b = Box::default();
    *value = 3;
    return b.Value;
}
fn main() { std::process::exit(Run()); }
