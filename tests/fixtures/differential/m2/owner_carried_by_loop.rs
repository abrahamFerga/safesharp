#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    let mut a = Box::default();
    while a.Value < 10 {
        let next = a.Value + 1;
        a = Pass(a);
        a.Value = next;
    }
    return a.Value;
}
fn main() { std::process::exit(Run()); }
