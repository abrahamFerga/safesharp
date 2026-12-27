#![allow(unused, non_snake_case)]
#[derive(Debug)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
type R = Result<Box<Node>, String>;
struct Holder { Content: R }
fn Make(value: i32) -> R { if value < 0 { Err(format!("e{}", value)) } else { Ok(Box::new(Node { Value: value, Next: Some(boxed(1)) })) } }
fn Look(result: &R) -> i32 {
    if let Ok(ok) = result { return ok.Value; }
    if let Err(err) = result { return -(err.len() as i32); }
    0
}
fn IsLarge(result: &R) -> bool { if let Ok(ok) = result { ok.Value > 3 && ok.Next.is_some() } else { false } }
fn Name(result: &R) -> &'static str { match result { Ok(_) => "ok", Err(_) => "err" } }
fn Not(result: &R) -> i32 { let Ok(ok) = result else { return -1; }; ok.Value }
fn main() {
    let result = Make(3);
    println!("{} {} {} {} {}", Look(&result), IsLarge(&result), Name(&result), Not(&result), result.is_err());
    if let Ok(ok) = &result { if let Some(next) = &ok.Next { println!("{}", next.Value + ok.Value); } }
    let holder = Holder { Content: result };
    println!("{} {}", Look(&holder.Content), holder.Content.is_ok());
}
