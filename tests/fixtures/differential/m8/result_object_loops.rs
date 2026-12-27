#![allow(unused, non_snake_case)]
#[derive(Debug)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
fn Make(value: i32) -> Result<Box<Node>, i32> { if value < 0 { Err(value) } else { Ok(boxed(value)) } }
fn Next(node: Box<Node>) -> Option<Box<Node>> { if node.Value == 0 { None } else { Some(Box::new(Node { Value: node.Value - 1, Next: Some(node) })) } }
fn main() {
    let mut list = None;
    for i in -2..4 {
        let result = Make(i);
        if result.is_err() { println!("{}", result.unwrap_err()); continue; }
        if i == 3 { break; }
        list = Some(Box::new(Node { Value: result.unwrap().Value, Next: list }));
    }
    let mut state = Make(3);
    while let Ok(ok) = &state { let next = ok.Value - 1; state = Make(next); }
    let mut current = Some(boxed(4));
    loop {
        let node = current.unwrap();
        current = Next(node);
        if current.is_none() { break; }
    }
}
