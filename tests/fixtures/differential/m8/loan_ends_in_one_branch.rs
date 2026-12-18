#![allow(unused, non_snake_case)]
fn Five() -> i32 { 5 }
fn Run() -> i32 {
    let mut x = 1;
    let y = Five();
    let r = &mut x;
    if y > 3 {
        *r = 2;
        x = x + 10;
    } else {
        *r = 4;
    }
    return x + y;
}
fn main() { std::process::exit(Run()); }
