#![allow(unused, non_snake_case)]
#[derive(Debug)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
fn Make(value: i32) -> Result<Box<Node>, String> { if value < 0 { return Err(format!("{} is negative", value)); } Ok(boxed(value)) }
fn Find(value: i32) -> Option<Box<Node>> { if value == 0 { None } else { Some(boxed(value)) } }
fn Take(result: Result<Box<Node>, String>) -> i32 { if result.is_ok() { result.unwrap().Value } else { result.unwrap_err().len() as i32 } }
fn Early(value: i32) -> i32 {
    let result = Make(value);
    if result.is_err() { return -1; }
    let mut node = result.unwrap();
    node.Value += 1;
    node.Value
}
fn Either(first: Result<Box<Node>, String>, second: Option<Box<Node>>) -> Box<Node> {
    if first.is_ok() { return first.unwrap(); }
    if second.is_some() { return second.unwrap(); }
    boxed(first.unwrap_err().len() as i32)
}
fn main() {
    let mut node = Make(7).unwrap();
    node.Next = Some(Make(8).unwrap());
    let mut result = Make(1);
    let isOne = result.is_ok() && result.unwrap().Value == 1;
    result = Make(-1);
    println!("{} {} {}", isOne, result.is_ok(), Take(result));
    println!("{} {}", Early(3), Either(Make(-1), Find(2)).Value);
    Make(10).unwrap();
}
