#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let n = 3;
    let mut span: &[i32] = &[];
    if n > 2 {
        let a: Box<[i32]> = if n > 3 { Box::new([n]) } else { Box::new([]) };
        span = &a[..];
    }
    span.len() as i32
}
fn main() { std::process::exit(run()); }
