#![allow(unused, non_snake_case)]
struct Box { Value: i32 }
fn Take(b: Box) -> i32 { b.Value }
fn main() {
    let a = Box { Value: 0 };
    let mut sum = 0;
    for i in 0..2 {
        sum += Take(a);
    }
    std::process::exit(sum);
}
