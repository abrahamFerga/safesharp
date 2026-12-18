#![allow(unused, non_snake_case)]
fn Run() -> i32 {
    let mut x = 0;
    let r = &mut x;
    let mut i = 0;
    while i < 3 {
        *r = *r + i;
        x = 10;
        i = i + 1;
    }
    return x;
}
fn main() { std::process::exit(Run()); }
