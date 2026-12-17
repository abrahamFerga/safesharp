#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    let mut total = 0;
    let mut i = 0;
    while i < 4 {
        let a = Make(i);
        if i == 1 || i == 3 { total = total + Take(a); }
        i = i + 1;
    }
    return total + 2;
}
fn main() { std::process::exit(Run()); }
