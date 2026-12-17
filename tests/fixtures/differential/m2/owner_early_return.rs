#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    let a = Make(1);
    let mut b = Make(2);
    if a.Value > 5 { return Take(a); }
    {
        let c = Make(3);
        if c.Value == 3 { return Take(c); }
        b.Value = c.Value;
    }
    return b.Value;
}
fn main() { std::process::exit(Run()); }
