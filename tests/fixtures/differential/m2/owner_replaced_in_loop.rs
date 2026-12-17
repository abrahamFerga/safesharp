#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    let mut a = Make(1);
    let mut total = 0;
    let mut i = 1;
    while i < 6 {
        total = total + Take(a);
        i = i + 1;
        a = Make(i);
    }
    return total;
}
fn main() { std::process::exit(Run()); }
