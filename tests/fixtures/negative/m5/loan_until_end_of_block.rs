#![allow(unused, non_snake_case)]
fn main() {
    let mut x = 1;
    let r = &mut x;
    *r = 2;
    std::process::exit(x);
}
