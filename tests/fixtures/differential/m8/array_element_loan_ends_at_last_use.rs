#![allow(unused, non_snake_case)]
fn Run() -> i32 {
    let mut a = vec![0; 2].into_boxed_slice();
    let first = &mut a[0];
    *first = 1;
    let second = &mut a[1];
    *second = 2;
    return *second + a[0];
}
fn main() { std::process::exit(Run()); }
