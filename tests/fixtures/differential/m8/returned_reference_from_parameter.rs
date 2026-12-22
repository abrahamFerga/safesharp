#![allow(unused, non_snake_case)]
fn First<'a>(a: &'a mut i32, b: &mut i32) -> &'a mut i32 {
    *b = *b + *a;
    return a;
}
fn Run() -> i32 {
    let mut x = 1;
    let mut y = 2;
    let r = First(&mut x, &mut y);
    y = y * 10;
    *r = *r + 4;
    *First(&mut x, &mut y) += 100;
    return (x + y) % 100;
}
fn main() { std::process::exit(Run()); }
