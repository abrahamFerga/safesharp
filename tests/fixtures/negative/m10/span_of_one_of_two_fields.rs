#![allow(unused, non_snake_case)]
struct Pair { first: Box<[i32]>, second: Box<[i32]> }
fn run() -> i32 {
    let mut pair = Pair { first: Box::new([1]), second: Box::new([2]) };
    let mut span = &mut pair.first[..];
    if span.len() == 1 {
        span = &mut pair.second[..];
    }
    pair.second = Box::new([3]);
    span[0]
}
fn main() { std::process::exit(run()); }
