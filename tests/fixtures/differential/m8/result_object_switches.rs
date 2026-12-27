#![allow(unused, non_snake_case)]
#[derive(Debug)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
type R = Result<Box<Node>, String>;
fn Make(value: i32) -> R { if value < 0 { Err("bad".to_string()) } else { Ok(boxed(value)) } }
fn Describe(result: &R) -> String { match result { Ok(ok) => format!("node {}", ok.Value), Err(err) => format!("error {}", err) } }
fn OrZero(option: &Option<Box<Node>>) -> i32 { match option { Some(some) => some.Value, _ => 0 } }
fn Raise(result: &mut R) { match result { Ok(ok) => ok.Value += 1, Err(_) => *result = Err("worse".to_string()) } }
fn Take(option: Option<Box<Node>>) -> Box<Node> { match option { Some(some) => return some, None => return boxed(-1) } }
fn main() {
    let mut result = Make(0);
    Raise(&mut result);
    println!("{}", Describe(&result));
    let some = Some(boxed(5));
    println!("{} {}", OrZero(&some), Take(some).Value);
}
