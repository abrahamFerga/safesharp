struct Node { next: Option<Box<Node>> }

fn clear(result: &mut Result<Node, i32>, next: &mut Option<Box<Node>>) {
    *result = Err(1);
    *next = None;
}

fn main() {
    let mut result: Result<Node, i32> = Ok(Node { next: None });
    if let Ok(ok) = &mut result {
        let next = &mut ok.next;
        clear(&mut result, next);
    }
}
