#![allow(unused, non_snake_case)]
fn F(a: &mut i32, b: &mut i32) { *b = 1; *a = 2; }
fn main() {
    let mut x = 0;
    F(&mut x, &mut x);
    std::process::exit(x);
}
