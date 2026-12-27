#![allow(unused, non_snake_case)]
#[derive(Debug)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
fn Half(value: i32) -> Result<i32, Box<Node>> { if value % 2 == 0 { Ok(value / 2) } else { Err(boxed(value)) } }
fn Choose(good: bool) -> Result<Box<Node>, Box<Node>> { if good { Ok(boxed(1)) } else { Err(boxed(2)) } }
fn Use(node: Box<Node>) -> i32 { node.Value }
fn main() {
    let error = Half(7).unwrap_err();
    println!("{}", error.Value);
    let other = Half(9);
    if other.is_err() { println!("{}", Use(other.unwrap_err())); }
    let mut either = Choose(true);
    match &mut either { Ok(ok) => ok.Value += 1, Err(err) => err.Value += 10 }
    println!("{}", if either.is_ok() { either.unwrap().Value } else { either.unwrap_err().Value });
}
