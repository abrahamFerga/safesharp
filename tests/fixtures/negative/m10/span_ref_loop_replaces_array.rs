#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[i32]> = Box::new([1, 2]);
    for x in a.iter_mut() {
        a = Box::new([0, 0, 0]);
        *x = 1;
    }
    a.len() as i32
}
fn main() { std::process::exit(run()); }
