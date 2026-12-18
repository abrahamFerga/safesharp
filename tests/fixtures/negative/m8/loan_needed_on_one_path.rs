#![allow(unused, non_snake_case)]
fn Five() -> i32 { 5 }
fn Run() -> i32 {
    let mut x = 1;
    let y = Five();
    let r = &mut x;
    x = 2;
    if y > 3 {
        *r = 4;
    }
    return x;
}
fn main() { std::process::exit(Run()); }
