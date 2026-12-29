#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let mut a: Box<[(i32, i32)]> = Box::new([(1, 2), (3, 4)]);
    let span: &mut [(i32, i32)] = &mut a[..];
    let mut sum = 0;
    for &(x, y) in span.iter() {
        span[1] = (0, 0);
        sum += x * y;
    }
    sum
}
fn main() { std::process::exit(run()); }
