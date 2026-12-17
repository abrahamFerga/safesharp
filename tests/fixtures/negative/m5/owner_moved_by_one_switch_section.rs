#![allow(unused, non_snake_case)]
struct Box { Value: i32 }
fn Take(b: Box) -> i32 { b.Value }
fn main() {
    let a = Box { Value: 0 };
    let mut n = a.Value;
    match n {
        0 => { n = Take(a); }
        1 => { n = 2; }
        _ => { }
    }
    std::process::exit(a.Value + n);
}
