#![allow(unused, non_snake_case)]
fn Run() -> i32 {
    let mut x = 1;
    let r = &mut x;
    x = 3;
    *r = 2;
    return x;
}
fn main() { std::process::exit(Run()); }
