#![allow(unused, non_snake_case)]
fn Add(target: &mut i32, amount: i32) { *target = *target + amount; }
fn Run() -> i32 {
    let mut x = 1;
    let r = &x;
    let y = *r;
    Add(&mut x, y);
    return x;
}
fn main() { std::process::exit(Run()); }
